using Credits;
using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Grpc.Net.Client;
Microsoft.IdentityModel.Logging.IdentityModelEventSource.ShowPII = true;
var builder = WebApplication.CreateBuilder(args);
var jwtKey = builder.Configuration["Jwt:Key"];

if (string.IsNullOrEmpty(jwtKey))
    throw new InvalidOperationException("JWT key is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "SCM403",

            ValidateAudience = true,
            ValidAudience = "SCM403Client",

            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)),

            ClockSkew = TimeSpan.Zero
        };
       options.Events = new JwtBearerEvents
{
    OnMessageReceived = context =>
{
    var accessToken = context.Request.Query["access_token"];

    if (!string.IsNullOrEmpty(accessToken) &&
        context.HttpContext.Request.Path.StartsWithSegments("/ws"))
    {
        context.Token = accessToken;
    }
    else
    {
        var header = context.Request.Headers.Authorization.ToString();

        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            context.Token = header.Substring(7).Trim();
        }
    }

    return Task.CompletedTask;
},
    OnAuthenticationFailed = context =>
{
    Console.WriteLine("JWT ERROR TYPE: " + context.Exception.GetType().FullName);
    Console.WriteLine("JWT ERROR DETAILS: " + context.Exception.ToString());

    return Task.CompletedTask;
}
};
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<NotificationService>();
builder.Services.AddServiceModelServices()
    .AddServiceModelMetadata();
    builder.Services.AddTransient<AvailabilitySoapService>();
builder.Services.AddSingleton(sp =>
{
    var handler = new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback =
            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
    };

    var channel = GrpcChannel.ForAddress(
        "https://localhost:7129",
        new GrpcChannelOptions { HttpHandler = handler }
    );

    return new CreditManager.CreditManagerClient(channel);
});
builder.Services.AddOpenApi();

var app = builder.Build();
var metadata = app.Services.GetRequiredService<ServiceMetadataBehavior>();
metadata.HttpGetEnabled = true;

app.UseServiceModel(serviceBuilder =>
{
    serviceBuilder.AddService<AvailabilitySoapService>();
    serviceBuilder.AddServiceEndpoint<AvailabilitySoapService, IAvailabilitySoapService>(
        new BasicHttpBinding(),
        "/AvailabilityService.svc"
    );
});
app.UseAuthentication();
app.UseAuthorization();
app.UseWebSockets();
app.MapPost("/api/token", (TokenRequest request) =>
{
    if (request.Role != "user" && request.Role != "admin")
        return Results.BadRequest("Invalid role.");

    var claims = new[]
    {
        new Claim(ClaimTypes.Name, request.Username),
        new Claim(ClaimTypes.Role, request.Role)
    };

    var credentials = new SigningCredentials(
        new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        SecurityAlgorithms.HmacSha256);

    var token = new JwtSecurityToken(
        issuer: "SCM403",
        audience: "SCM403Client",
        claims: claims,
        expires: DateTime.UtcNow.AddMinutes(30),
        signingCredentials: credentials);

    return Results.Ok(new
    {
        token = new JwtSecurityTokenHandler().WriteToken(token)
    });
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Temporary in-memory storage
var rentals = new Dictionary<int, RentalTransaction>();
int nextId = 1;

// GET: Get all rentals
app.MapGet("/api/rentals", () =>
{
    return Results.Ok(rentals.Values);
}).RequireAuthorization();

// GET: Get one rental by ID
app.MapGet("/api/rentals/{id}", (int id) =>
{
    if (!rentals.TryGetValue(id, out var rental))
        return Results.NotFound("Rental not found.");

    return Results.Ok(rental);
}).RequireAuthorization();

// POST: Create a rental
app.MapPost("/api/rentals", async (
    RentalRequest request,
    CreditManager.CreditManagerClient client,
    NotificationService notifications) =>
{
    if (string.IsNullOrWhiteSpace(request.ResourceId))
        return Results.BadRequest("Resource ID is required.");

    if (request.Quantity <= 0)
        return Results.BadRequest("Quantity must be greater than zero.");

    if (request.Days < 1 || request.Days > 4)
        return Results.BadRequest("Rental days must be between 1 and 4.");

    var id = nextId;
    var credits = request.Quantity * request.Days;
    var reservationId = $"{id}-{Guid.NewGuid()}";

    try
    {
        var result = await client.ReserveCreditsAsync(
            new ReservationRequest
            {
                ResourceId = request.ResourceId,
                TransactionId = reservationId,
                Credits = credits
            });

        if (!result.Success)
            return Results.BadRequest(result.Message);

        var rental = new RentalTransaction(
            id,
            request.ResourceId,
            request.Quantity,
            request.Days,
            credits,
            reservationId
        );

        rentals.Add(id, rental);
        nextId++;
        await notifications.NotifyAllAsync(
    $"New rental created: {System.Text.Json.JsonSerializer.Serialize(rental)}"
);

        return Results.Created($"/api/rentals/{id}", rental);
    }
    catch (Grpc.Core.RpcException)
    {
        return Results.StatusCode(503);
    }
}).RequireAuthorization();

// PUT: Update a rental

app.MapPut("/api/rentals/{id}", async (
    int id,
    RentalRequest request,
    CreditManager.CreditManagerClient client,
    NotificationService notifications) =>
{
    if (!rentals.TryGetValue(id, out var oldRental))
        return Results.NotFound("Rental not found.");

    if (string.IsNullOrWhiteSpace(request.ResourceId))
        return Results.BadRequest("Resource ID is required.");

    if (request.Quantity <= 0)
        return Results.BadRequest("Quantity must be greater than zero.");

    if (request.Days < 1 || request.Days > 4)
        return Results.BadRequest("Rental days must be between 1 and 4.");

    var newCredits = request.Quantity * request.Days;

    try
    {
        var release = await client.ReleaseCreditsAsync(
            new ReservationRequest
            {
                ResourceId = oldRental.ResourceId,
                TransactionId = oldRental.ReservationId
            });

        if (!release.Success)
            return Results.BadRequest(release.Message);

        var newReservationId = $"{id}-{Guid.NewGuid()}";

        var reserve = await client.ReserveCreditsAsync(
            new ReservationRequest
            {
                ResourceId = request.ResourceId,
                TransactionId = newReservationId,
                Credits = newCredits
            });

        if (!reserve.Success)
        {
            await client.ReserveCreditsAsync(
                new ReservationRequest
                {
                    ResourceId = oldRental.ResourceId,
                    TransactionId = id.ToString() + "-restore",
                    Credits = oldRental.Credits
                });

            return Results.BadRequest(reserve.Message);
        }

        var updatedRental = new RentalTransaction(
            id,
            request.ResourceId,
            request.Quantity,
            request.Days,
            newCredits,
            newReservationId
            
        );

        rentals[id] = updatedRental;
        await notifications.NotifyAllAsync(
    $"Rental updated: {System.Text.Json.JsonSerializer.Serialize(updatedRental)}"
);

        return Results.Ok(updatedRental);
    }
    catch (Grpc.Core.RpcException)
    {
        return Results.StatusCode(503);
    }
}).RequireAuthorization(policy => policy.RequireRole("admin"));


// DELETE: Delete a rental
app.MapDelete("/api/rentals/{id}", async (
    int id,
    CreditManager.CreditManagerClient client,
    NotificationService notifications) =>
{
    if (!rentals.TryGetValue(id, out var rental))
        return Results.NotFound("Rental not found.");

    try
    {
        var result = await client.ReleaseCreditsAsync(
            new ReservationRequest
            {
                ResourceId = rental.ResourceId,
                TransactionId = rental.ReservationId
            });

        if (!result.Success)
            return Results.BadRequest(result.Message);

        rentals.Remove(id);
        await notifications.NotifyAllAsync(
    $"Rental deleted: {id}"
);

        return Results.NoContent();
    }
    catch (Grpc.Core.RpcException)
    {
        return Results.StatusCode(503);
    }
}).RequireAuthorization(policy => policy.RequireRole("admin"));

app.MapGet("/api/test-capacity/{id}", async (
    string id,
    CreditManager.CreditManagerClient client) =>
{
    try
    {
        var result = await client.GetCapacityAsync(
            new CapacityRequest { ResourceId = id }
        );

        return Results.Ok(new
        {
            result.ResourceId,
            result.Capacity
        });
    }
    catch (Grpc.Core.RpcException ex)
    {
        return Results.Problem(ex.Status.Detail);
    }
});


app.MapGet("/ws", async (
    HttpContext context,
    NotificationService notifications) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();

    var clientId = notifications.AddClient(socket);
    var buffer = new byte[1024];

    try
    {
        while (socket.State == System.Net.WebSockets.WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(
                buffer,
                context.RequestAborted
            );

            if (result.MessageType == System.Net.WebSockets.WebSocketMessageType.Close)
                break;
        }
    }
    finally
    {
        notifications.RemoveClient(clientId);

        if (socket.State == System.Net.WebSockets.WebSocketState.Open)
        {
            await socket.CloseAsync(
                System.Net.WebSockets.WebSocketCloseStatus.NormalClosure,
                "Connection closed",
                CancellationToken.None
            );
        }
    }
}).RequireAuthorization();
app.Run();

record RentalRequest(
    string ResourceId,
    int Quantity,
    int Days
);

record RentalTransaction(
    int Id,
    string ResourceId,
    int Quantity,
    int Days,
    int Credits,
    string ReservationId

);
record TokenRequest(string Username, string Role);