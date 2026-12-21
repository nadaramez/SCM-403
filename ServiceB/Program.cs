
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<CreditManagerService>();

app.MapGet("/", () => "ServiceB gRPC is running.");

app.Run();
