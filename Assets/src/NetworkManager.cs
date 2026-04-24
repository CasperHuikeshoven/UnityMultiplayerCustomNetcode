using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class NetworkManager : MonoBehaviour
{
    public bool JoinedRoom = false;
    public bool IsHost = false;
    public bool IsClient = false;
    public int MyId = 0;
    public int RoomId = 0;
    private bool disconnected = false;
    Socket tcpSocket;
    IPEndPoint serverEndPoint;


    //ui
    public TMP_InputField RoomIdInput;
    public TMP_InputField ClientIdInput;
    public TMP_InputField MessageInput;
    public TMP_InputField ServerIpInput;
    public TMP_Text ReceivedText;
    public GameObject ConnectPanel;
    public GameObject MessagePanel;
    //objects
    private Dictionary<Guid, NetworkBehaviour> NetworkObjects = new(); 
    private ConcurrentQueue<string> QueuedMessages = new();

    void Start()
    {
        IPHostEntry host = Dns.GetHostEntry(Dns.GetHostName());
        IPAddress iPAddress = null;
        foreach(IPAddress ip in host.AddressList)
        {
            if(ip.AddressFamily == AddressFamily.InterNetwork)
            {
                iPAddress = ip;
            }
        }

        Debug.Log(iPAddress.ToString());

        SetCorrectUI();
    }

    void Update()
    {
        while(QueuedMessages.Count > 0)
        {
            if(!QueuedMessages.TryDequeue(out var text)) continue;
            ReceivedText.text = text + "\n" + ReceivedText.text;
        }
        if(disconnected)
        {
            disconnected = false;
            Reset();
        }
    }

    public void StartServer()
    {
        _ = StartServerAsync();
    }

    private async Task StartServerAsync()
    {
        if(JoinedRoom) return;

        MyId = int.Parse(ClientIdInput.text);
        RoomId = int.Parse(RoomIdInput.text);

        serverEndPoint = new IPEndPoint(IPAddress.Parse(ServerIpInput.text), 25565);

        tcpSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await tcpSocket.ConnectAsync(serverEndPoint);

            tcpSocket.Send(CreateServerMessage());

            Thread listenThread = new Thread(HandleTcp)
            {
                IsBackground = true
            };
            listenThread.Start();
            JoinedRoom = true;
            IsHost = true;

            QueuedMessages.Enqueue("Connected");
            SetCorrectUI();
        }
        catch(Exception e)
        {
            QueuedMessages.Enqueue("Connection failed: " + e.Message);
        }
    }

    public void JoinServer()
    {
        _ = JoinServerAsync();
    }

    private async Task JoinServerAsync()
    {
        if(JoinedRoom) return;

        MyId = int.Parse(ClientIdInput.text);
        RoomId = int.Parse(RoomIdInput.text);

        serverEndPoint = new IPEndPoint(IPAddress.Parse(ServerIpInput.text), 25565);

        tcpSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await tcpSocket.ConnectAsync(serverEndPoint);

            tcpSocket.Send(JoinServerMessage());

            Thread listenThread = new Thread(HandleTcp)
            {
                IsBackground = true
            };
            listenThread.Start();
            JoinedRoom = true;
            IsClient = true;

            QueuedMessages.Enqueue("Connected");
            SetCorrectUI();
        }
        catch(Exception e)
        {
            QueuedMessages.Enqueue("Connection failed: " + e.Message);
        }
    }

    public void SendMessage()
    {
        byte[] message = Encoding.ASCII.GetBytes(MessageInput.text);
        tcpSocket.Send(CreateMessage(MessageType.Else, message));
    }

    private void HandleTcp()
    {
        byte[] lengthBuffer = new byte[4];
        while(true)
        {
            try
            {
                ReadSocket(tcpSocket, lengthBuffer, 4);
                int length = BitConverter.ToInt32(lengthBuffer, 0);

                byte[] messageBuffer = new byte[length];
                ReadSocket(tcpSocket, messageBuffer, length);

                int roomId = BitConverter.ToInt32(messageBuffer, 0);
                int clientId = BitConverter.ToInt32(messageBuffer, 4);
                int action = BitConverter.ToInt32(messageBuffer, 8);

                byte[] payload = new byte[length - 12];
                Array.Copy(messageBuffer, 12, payload, 0, payload.Length);
                
                string message = Encoding.ASCII.GetString(payload);

                if(action == (int)MessageType.Else || action == (int)MessageType.FromClientToClients)
                {
                    QueuedMessages.Enqueue(clientId + ": " + message);
                }
                else if(action == (int)MessageType.Disconnect)
                {
                    QueuedMessages.Enqueue(clientId + ": Disconnected!");
                }
                

                if(IsHost)
                {
                    tcpSocket.Send(ResentMessage(payload, clientId));
                }
            }
            catch(SocketException)
            {
                QueuedMessages.Enqueue("Lost connection to host!");
                disconnected = true;
                break;
            }
        }
    }

    private void ReadSocket(Socket socket, byte[] buffer, int length)
    {
        int received = 0;

        while(received < length)
        {
            int r = socket.Receive(buffer, received, length - received, SocketFlags.None);
            if(r <= 0)
            {
                throw new SocketException();
            }

            received += r;
        }
    }

    private byte[] CreateMessage(MessageType action, byte[] payload = null)
    {
        payload ??= Array.Empty<byte>();
        int length = 12 + payload.Length;

        byte[] bytes = new byte[length + 4];
        int offset = 0;
        Array.Copy(BitConverter.GetBytes(length), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes(RoomId), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes(MyId), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes((int)action), 0, bytes, offset, 4);
        offset += 4;

        if(payload.Length > 0)
        {
            Array.Copy(payload, 0, bytes, offset, payload.Length);
        }
        
        return bytes;
    }

    private byte[] ResentMessage(byte[] payload, int clientId)
    {
        int length = 12 + payload.Length;

        byte[] bytes = new byte[length + 4];
        int offset = 0;
        Array.Copy(BitConverter.GetBytes(length), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes(RoomId), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes(clientId), 0, bytes, offset, 4);
        offset += 4;

        Array.Copy(BitConverter.GetBytes((int)MessageType.FromClientToClients), 0, bytes, offset, 4);
        offset += 4;

        if(payload.Length > 0)
        {
            Array.Copy(payload, 0, bytes, offset, payload.Length);
        }
        
        return bytes;
    }

    private byte[] CreateServerMessage()
    {
        return CreateMessage(MessageType.StartServer);
    }

    private byte[] JoinServerMessage()
    {
        return CreateMessage(MessageType.JoinServer);
    }

    private void Reset()
    {
        JoinedRoom = false;
        IsHost = false;
        IsClient = false;
        tcpSocket = null;
        serverEndPoint = null;
        MyId = 0;
        RoomId = 0;
        SetCorrectUI();
    }

    private void SetCorrectUI()
    {
        if (JoinedRoom)
        {
            MessagePanel.SetActive(true);
            ConnectPanel.SetActive(false);
            return;
        }
        MessagePanel.SetActive(false);
        ConnectPanel.SetActive(true);
    }
}
