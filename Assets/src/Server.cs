using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public static class Server
{

    public static Socket Start(IPAddress iPAddress)
    {
        Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        IPEndPoint localEndPoint = new IPEndPoint(iPAddress, 25565);
        socket.Bind(localEndPoint);
        socket.Listen(10);
        return socket;
    }
}