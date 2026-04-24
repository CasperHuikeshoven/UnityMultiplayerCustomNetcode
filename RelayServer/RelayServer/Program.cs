using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Net;
using System.Net.Sockets;

namespace RelayServer;

public class Program
{
    private static ConcurrentDictionary<int, Room> rooms = [];
    private static TcpListener tcpListener;
    static void Main(string[] args)
    {
        IPAddress? ipAddress = null;
        IPHostEntry host = Dns.GetHostEntry(Dns.GetHostName());
        foreach (IPAddress ip in host.AddressList)
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                ipAddress = ip;
                break;
            }
        }

        if (ipAddress == null) return;

        IPEndPoint localEndPoint = new IPEndPoint(ipAddress, 25565);

        tcpListener = new TcpListener(localEndPoint);
        tcpListener.Start();

        Thread tcpThread = new Thread(TcpListen) { IsBackground = true };
        tcpThread.Start();

        while (true)
        {
            Console.ReadLine();
        }
    }

    private static void TcpListen()
    {
        while (true)
        {
            try
            {
                var client = tcpListener.AcceptTcpClient();
                Thread clientThread = new Thread(HandleTcpClient)
                {
                    IsBackground = true
                };
                clientThread.Start(client);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                break;
            }
        }
    }

    private static void HandleTcpClient(object obj)
    {
        if (obj is not TcpClient client) return;
        Console.WriteLine("Client joined with: " + client.Client.RemoteEndPoint);
        Client? currentClient = null;
        var stream = client.GetStream();
        byte[] lengthBuffer = new byte[4];
        while (true)
        {
            try
            {
                ReadSocket(stream, lengthBuffer, 4);
                int length = BitConverter.ToInt32(lengthBuffer, 0);

                byte[] bytes = new byte[length];
                ReadSocket(stream, bytes, length);

                int roomId = BitConverter.ToInt32(bytes, 0);
                int clientId = BitConverter.ToInt32(bytes, 4);
                int action = BitConverter.ToInt32(bytes, 8);

                if (action == 1) // create server
                {
                    currentClient = new(clientId, client.Client.RemoteEndPoint!, roomId) { TcpClient = client };
                    Room room = new Room(roomId, currentClient);

                    rooms.TryAdd(roomId, room);

                    Console.WriteLine(clientId + ": created a room");
                }
                else if (action == 2) // join server
                {
                    currentClient = new(clientId, client.Client.RemoteEndPoint!, roomId) { TcpClient = client };
                    if (rooms.TryGetValue(roomId, out var room))
                    {
                        room.Clients.TryAdd(clientId, currentClient);
                        Console.WriteLine(clientId + ": joined");
                        continue;
                    }

                    Console.WriteLine(clientId + ": there was no room, so connection closed!");
                    throw new Exception("No room to be joined!");
                }
                else if (action == 3) // from client to host to other clients
                {
                    if (rooms.TryGetValue(roomId, out var room) && room.Host != null)
                    {
                        Console.WriteLine(clientId + ": send a message");
                        foreach ((_, var c) in room.Clients)
                        {
                            if (c.Id == clientId) continue;
                            SendWithLength(c.TcpClient, bytes);
                        }
                    }
                }
                else if (action == 4) // from host to all clients
                {
                    if (rooms.TryGetValue(roomId, out var room) && room.Host != null)
                    {
                        if (room.Host.Id != clientId)
                        {
                            Console.WriteLine(clientId + ": send a message to host");
                            SendWithLength(room.Host.TcpClient, bytes);
                            continue;
                        }
                        Console.WriteLine("Host: send a message");
                        foreach ((_, var c) in room.Clients)
                        {
                            SendWithLength(c.TcpClient, bytes);
                        }
                    }
                }
                else // to host
                {
                    if (rooms.TryGetValue(roomId, out var room) && room.Host != null)
                    {
                        Console.WriteLine(clientId + ": send a message");
                        if (room.Host.Id != clientId) SendWithLength(room.Host.TcpClient, bytes);
                    }
                }
            }
            catch (Exception e)
            {
                if (currentClient != null)
                {
                    if (!rooms.TryGetValue(currentClient.RoomId, out var room)) break;
                    if (currentClient.Id == room.Host.Id)
                    {
                        rooms.TryRemove(room.Id, out var _);
                        break;
                    }
                    SendWithLength(room.Host.TcpClient, CreateDisconnectMessage(currentClient));
                    room.RemoveClient(currentClient);
                    break;
                }
            }
        }
    }

    private static byte[] CreateDisconnectMessage(Client client)
    {
        int length = 12;

        byte[] bytes = new byte[length];
        int offset = 0;

        Array.Copy(BitConverter.GetBytes(client.RoomId), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes(client.Id), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes(0), 0, bytes, offset, 4);

        return bytes;
    }

    private static void SendWithLength(TcpClient client, byte[] bytes)
    {
        byte[] length = BitConverter.GetBytes(bytes.Length);

        var stream = client.GetStream();
        stream.Write(length, 0, 4);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static void ReadSocket(NetworkStream stream, byte[] buffer, int length)
    {
        int received = 0;

        while (received < length)
        {
            int r = stream.Read(buffer, received, length - received);
            if (r <= 0)
            {
                throw new Exception("Disconnected");
            }

            received += r;
        }
    }
}

public class Room
{
    public int Id { get; set; }
    public Client Host { get; set; }
    public ConcurrentDictionary<int, Client> Clients { get; set; } = new();

    public Room(int id, Client host)
    {
        Id = id;
        Host = host;
    }

    public void RemoveClient(Client client)
    {
        Clients.TryRemove(client.Id, out var _);
    }
}

public class Client
{
    public int Id { get; set; }
    public EndPoint RemoteIP { get; set; }
    public TcpClient TcpClient { get; set; } = null!;
    public int RoomId { get; set; }

    public Client(int id, EndPoint remoteIP, int roomId)
    {
        Id = id;
        RemoteIP = remoteIP;
        RoomId = roomId;
    }
}
