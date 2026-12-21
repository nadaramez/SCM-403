
using Credits;

public class CreditManagerService : CreditManager.CreditManagerBase
{
    private static readonly Dictionary<string, int> Resources = new()
    {
        ["403-R1"] = 423,
        ["403-R2"] = 428,
        ["403-R3"] = 433
    };

    private static readonly Dictionary<string, (string ResourceId, int Credits)> Reservations = new();
    private static readonly HashSet<string> Released = new();
    private static readonly object LockObject = new();

    public override Task<CapacityReply> GetCapacity(
        CapacityRequest request,
        Grpc.Core.ServerCallContext context)
    {
        lock (LockObject)
        {
            if (!Resources.TryGetValue(request.ResourceId, out var capacity))
                throw new Grpc.Core.RpcException(
                    new Grpc.Core.Status(Grpc.Core.StatusCode.NotFound, "Resource not found"));

            return Task.FromResult(new CapacityReply
            {
                ResourceId = request.ResourceId,
                Capacity = capacity
            });
        }
    }

    public override Task<OperationReply> ReserveCredits(
        ReservationRequest request,
        Grpc.Core.ServerCallContext context)
    {
        lock (LockObject)
        {
            if (!Resources.ContainsKey(request.ResourceId))
                return Task.FromResult(new OperationReply { Success = false, Message = "Resource not found" });

            if (string.IsNullOrWhiteSpace(request.TransactionId) || request.Credits <= 0)
                return Task.FromResult(new OperationReply { Success = false, Message = "Invalid request" });

            if (Reservations.ContainsKey(request.TransactionId))
                return Task.FromResult(new OperationReply { Success = false, Message = "Duplicate transaction" });

            if (Resources[request.ResourceId] < request.Credits)
                return Task.FromResult(new OperationReply { Success = false, Message = "Insufficient capacity" });

            Resources[request.ResourceId] -= request.Credits;
            Reservations[request.TransactionId] = (request.ResourceId, request.Credits);

            return Task.FromResult(new OperationReply
            {
                Success = true,
                Message = "Credits reserved",
                RemainingCapacity = Resources[request.ResourceId]
            });
        }
    }

    public override Task<OperationReply> ReleaseCredits(
        ReservationRequest request,
        Grpc.Core.ServerCallContext context)
    {
        lock (LockObject)
        {
            if (Released.Contains(request.TransactionId))
                return Task.FromResult(new OperationReply { Success = true, Message = "Already released" });

            if (!Reservations.TryGetValue(request.TransactionId, out var reservation))
                return Task.FromResult(new OperationReply { Success = false, Message = "Reservation not found" });

            if (reservation.ResourceId != request.ResourceId)
                return Task.FromResult(new OperationReply { Success = false, Message = "Resource mismatch" });

            Resources[reservation.ResourceId] += reservation.Credits;
            Released.Add(request.TransactionId);

            return Task.FromResult(new OperationReply
            {
                Success = true,
                Message = "Credits released",
                RemainingCapacity = Resources[reservation.ResourceId]
            });
        }
    }
}
