namespace Jaket.Net.Endpoints;

using System.IO;

using Jaket.Content;
using Jaket.IO;
using Jaket.Net.Admin;

/// <summary> Endpoint of a network connection that processes incoming data via packet handlers. </summary>
public abstract class Endpoint
{
    /// <summary> Handlers of incoming data packets. </summary>
    protected PacketHandler[] handlers = new PacketHandler[32];
    /// <summary> Counter showing the pool that will be included in the next snapshot. </summary>
    protected int pool;

    /// <summary> Creates handlers to process incoming data. </summary>
    public abstract void Create();
    /// <summary> Updates various stuff in the endpoint. </summary>
    public abstract void Update();
    /// <summary> Closes the connection to the endpoint. </summary>
    public abstract void Close();

    /// <summary> Adds a new handler to the endpoint. </summary>
    public void Listen(PacketType type, PacketHandler listener) => handlers[(int)type] = listener;

    /// <summary> Adds a new handler to the endpoint. </summary>
    public void Listen(PacketType type, Cons<Reader> listener) => handlers[(int)type] = (con, sender, data, size) => listener(data);

    /// <summary> Handles the incoming data packet. </summary>
    public void Handle(P2PConnection con, uint sender, Ptr data, int size)
    {
        if (size < 1 || data == Ptr.Zero) return;

        try
        {
            Reader r = new(data, size);
            var type = r.PacketType();

            if ((int)type < 0 || (int)type >= handlers.Length || handlers[(int)type] == null) return;
            if (Networking.Loading && type != PacketType.Level && type != PacketType.ImageHeader && type != PacketType.ImageChunk) return;

            handlers[(int)type](con, sender, r, size);
            Stats.ReadBs += size;
        }
        catch (InvalidDataException ex)
        {
            Log.Warning($"[NET] Dropped malformed packet from {sender} (size={size}): {ex.Message}");
        }
    }

    /// <summary> Forwards the packet to all of the clients. </summary>
    public void Redirect(Reader data, int size, P2PConnection ignore)
    {
        if (size < 1 || size > data.Length) return;
        Networking.Connections.Each(c => c != ignore, c => Networking.Send(c, data.Memory, size));
    }

    /// <summary> Verifies the identifier and then forwards. </summary>
    public bool Redirect(ref Reader data, int size, P2PConnection ignore, uint sender)
    {
        if (size < 5 || data.Length < 5 || data.Remaining < 4)
        {
            Log.Warning($"[NET] Dropped truncated redirected packet from {sender} (size={size}, remaining={data.Remaining})");
            return false;
        }

        var valid = data.Id() == sender;
        if (valid) Redirect(data, size, ignore);
        else
        {
            Administration.Ban(sender);
            Log.Warning($"[ADMIN] {sender} was blocked: falsification of identifier");
        }
        return valid;
    }

    /// <summary> Backbone of the entire project networking. </summary>
    public delegate void PacketHandler(P2PConnection con, uint sender, Reader data, int size);
}
