
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

public class NotificationService
{
    private readonly ConcurrentDictionary<Guid, WebSocket> _clients = new();

    public Guid AddClient(WebSocket socket)
    {
        var id = Guid.NewGuid();
        _clients.TryAdd(id, socket);
        return id;
    }

    public void RemoveClient(Guid id)
    {
        _clients.TryRemove(id, out _);
    }

    public async Task NotifyAllAsync(string message)
    {
        var bytes = Encoding.UTF8.GetBytes(message);

        foreach (var client in _clients)
        {
            var socket = client.Value;

            if (socket.State != WebSocketState.Open)
            {
                RemoveClient(client.Key);
                continue;
            }

            try
            {
                await socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    true,
                    CancellationToken.None
                );
            }
            catch (WebSocketException)
            {
                RemoveClient(client.Key);
            }
        }
    }
}

