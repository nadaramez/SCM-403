
using CoreWCF;
using System.Runtime.Serialization;
using Credits;

[ServiceContract]
public interface IAvailabilitySoapService
{
    [OperationContract]
    Task<AvailabilityResponse> GetAvailability(string resourceId);
}

[DataContract]
public class AvailabilityResponse
{
    [DataMember(Order = 1)]
    public string ResourceId { get; set; } = "";

    [DataMember(Order = 2)]
    public int Capacity { get; set; }
}

[ServiceBehavior(
    InstanceContextMode = InstanceContextMode.PerCall,
    IncludeExceptionDetailInFaults = true)]
public class AvailabilitySoapService : IAvailabilitySoapService
{
    private readonly CreditManager.CreditManagerClient _client;

    public AvailabilitySoapService(CreditManager.CreditManagerClient client)
    {
        _client = client;
    }

    public async Task<AvailabilityResponse> GetAvailability(string resourceId)
    {
        if (string.IsNullOrWhiteSpace(resourceId))
            throw new FaultException("Resource ID is required.");

        try
        {
            var result = await _client.GetCapacityAsync(
                new CapacityRequest { ResourceId = resourceId }
            );

            return new AvailabilityResponse
            {
                ResourceId = result.ResourceId,
                Capacity = result.Capacity
            };
        }
        catch (Grpc.Core.RpcException)
        {
            throw new FaultException("Resource not found or ServiceB is unavailable.");
        }
    }
}
