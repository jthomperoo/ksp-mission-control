using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;

namespace KspMissionControl
{
    class WebServer
    {
        private TcpListener listener;
        private Thread acceptThread;
        private volatile bool running;
        private readonly List<Thread> clientThreads = new List<Thread>();
        private readonly List<NetworkStream> connectedClients = new List<NetworkStream>();
        private readonly Queue<string> commandQueue = new Queue<string>();
        private readonly object commandLock = new object();
        private readonly string webRoot;
        private CameraCapture cameraCapture;

        private const string WebSocketGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        private static readonly Dictionary<string, string> MimeTypes = new Dictionary<string, string>
        {
            { ".html", "text/html; charset=utf-8" },
            { ".css", "text/css; charset=utf-8" },
            { ".js", "application/javascript; charset=utf-8" },
            { ".json", "application/json; charset=utf-8" },
            { ".png", "image/png" },
            { ".jpg", "image/jpeg" },
            { ".jpeg", "image/jpeg" },
            { ".gif", "image/gif" },
            { ".svg", "image/svg+xml" },
            { ".ico", "image/x-icon" },
            { ".woff", "font/woff" },
            { ".woff2", "font/woff2" },
        };

        public WebServer(string webRoot)
        {
            this.webRoot = Path.GetFullPath(webRoot);
        }

        public void SetCameraCapture(CameraCapture capture)
        {
            this.cameraCapture = capture;
        }

        public void Start(int port)
        {
            running = true;
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            acceptThread = new Thread(AcceptLoop);
            acceptThread.IsBackground = true;
            acceptThread.Start();
        }

        public void Stop()
        {
            running = false;
            if (listener != null)
                listener.Stop();
            if (acceptThread != null)
                acceptThread.Join(2000);
            lock (clientThreads)
            {
                foreach (var t in clientThreads)
                    t.Join(1000);
                clientThreads.Clear();
            }
        }

        private void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    Thread t = new Thread(() => HandleClient(client));
                    t.IsBackground = true;
                    lock (clientThreads)
                        clientThreads.Add(t);
                    t.Start();
                }
                catch (SocketException)
                {
                    break;
                }
            }
        }

        private void HandleClient(TcpClient client)
        {
            try
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                {
                    stream.ReadTimeout = 5000;
                    byte[] buffer = new byte[4096];
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                        return;

                    string request = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    string[] lines = request.Split(new[] { "\r\n" }, StringSplitOptions.None);

                    if (IsWebSocketUpgrade(lines))
                    {
                        string key = GetHeader(lines, "Sec-WebSocket-Key");
                        if (key != null)
                        {
                            SendWebSocketHandshake(stream, key);
                            HandleWebSocketConnection(stream);
                        }
                    }
                    else
                    {
                        string requestPath = ParseRequestPath(lines[0]);
                        ServeHttp(stream, requestPath);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.Log("[KspMissionControl] Client error: " + e.Message);
            }
            finally
            {
                lock (clientThreads)
                    clientThreads.Remove(Thread.CurrentThread);
            }
        }

        private string ParseRequestPath(string requestLine)
        {
            // e.g. "GET /style.css HTTP/1.1"
            string[] parts = requestLine.Split(' ');
            if (parts.Length < 2)
                return "/";
            string path = parts[1];
            // Strip query string
            int q = path.IndexOf('?');
            if (q >= 0)
                path = path.Substring(0, q);
            return path;
        }

        private void ServeHttp(NetworkStream stream, string requestPath)
        {
            // Camera image route: /camera/{index}.jpg
            if (requestPath.StartsWith("/camera/") && requestPath.EndsWith(".jpg"))
            {
                ServeCameraImage(stream, requestPath);
                return;
            }

            if (requestPath == "/")
                requestPath = "/index.html";

            // Normalize to relative path
            string relativePath = requestPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string filePath = Path.GetFullPath(Path.Combine(webRoot, relativePath));

            // Path traversal prevention
            if (!filePath.StartsWith(webRoot))
            {
                ServeError(stream, 403, "Forbidden");
                return;
            }

            if (!File.Exists(filePath))
            {
                ServeError(stream, 404, "Not Found");
                return;
            }

            byte[] body = File.ReadAllBytes(filePath);
            string ext = Path.GetExtension(filePath).ToLower();
            string contentType;
            if (!MimeTypes.TryGetValue(ext, out contentType))
                contentType = "application/octet-stream";

            string header = "HTTP/1.1 200 OK\r\n"
                          + "Content-Type: " + contentType + "\r\n"
                          + "Content-Length: " + body.Length + "\r\n"
                          + "Connection: close\r\n"
                          + "\r\n";
            byte[] headerBytes = Encoding.UTF8.GetBytes(header);
            stream.Write(headerBytes, 0, headerBytes.Length);
            stream.Write(body, 0, body.Length);
        }

        private void ServeError(NetworkStream stream, int statusCode, string statusText)
        {
            string body = "<html><body><h1>" + statusCode + " " + statusText + "</h1></body></html>";
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            string header = "HTTP/1.1 " + statusCode + " " + statusText + "\r\n"
                          + "Content-Type: text/html; charset=utf-8\r\n"
                          + "Content-Length: " + bodyBytes.Length + "\r\n"
                          + "Connection: close\r\n"
                          + "\r\n";
            byte[] headerBytes = Encoding.UTF8.GetBytes(header);
            stream.Write(headerBytes, 0, headerBytes.Length);
            stream.Write(bodyBytes, 0, bodyBytes.Length);
        }

        private void ServeCameraImage(NetworkStream stream, string requestPath)
        {
            // Parse index from /camera/{index}.jpg
            string segment = requestPath.Substring("/camera/".Length);
            segment = segment.Substring(0, segment.Length - ".jpg".Length);

            int index;
            if (!int.TryParse(segment, out index) || cameraCapture == null)
            {
                ServeError(stream, 404, "Not Found");
                return;
            }

            byte[] imageData = cameraCapture.GetCameraImage(index);
            if (imageData == null)
            {
                ServeError(stream, 404, "Not Found");
                return;
            }

            string header = "HTTP/1.1 200 OK\r\n"
                          + "Content-Type: image/jpeg\r\n"
                          + "Content-Length: " + imageData.Length + "\r\n"
                          + "Cache-Control: no-cache\r\n"
                          + "Connection: close\r\n"
                          + "\r\n";
            byte[] headerBytes = Encoding.UTF8.GetBytes(header);
            stream.Write(headerBytes, 0, headerBytes.Length);
            stream.Write(imageData, 0, imageData.Length);
        }

        private bool IsWebSocketUpgrade(string[] lines)
        {
            string upgrade = GetHeader(lines, "Upgrade");
            return upgrade != null && upgrade.ToLower() == "websocket";
        }

        private string GetHeader(string[] lines, string name)
        {
            string prefix = name.ToLower() + ":";
            foreach (string line in lines)
            {
                if (line.ToLower().StartsWith(prefix))
                    return line.Substring(prefix.Length).Trim();
            }
            return null;
        }

        private void SendWebSocketHandshake(NetworkStream stream, string clientKey)
        {
            SHA1 sha1 = new SHA1CryptoServiceProvider();
            byte[] hash = sha1.ComputeHash(Encoding.ASCII.GetBytes(clientKey + WebSocketGuid));
            string acceptKey = Convert.ToBase64String(hash);

            string response = "HTTP/1.1 101 Switching Protocols\r\n"
                            + "Upgrade: websocket\r\n"
                            + "Connection: Upgrade\r\n"
                            + "Sec-WebSocket-Accept: " + acceptKey + "\r\n"
                            + "\r\n";
            byte[] bytes = Encoding.UTF8.GetBytes(response);
            stream.Write(bytes, 0, bytes.Length);
        }

        public string DequeueCommand()
        {
            lock (commandLock)
            {
                if (commandQueue.Count > 0)
                    return commandQueue.Dequeue();
                return null;
            }
        }

        public void Broadcast(string message)
        {
            byte[] frame = WebSocketFrame.Text(message).ToBytes();
            lock (connectedClients)
            {
                for (int i = connectedClients.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        connectedClients[i].Write(frame, 0, frame.Length);
                    }
                    catch
                    {
                        connectedClients.RemoveAt(i);
                    }
                }
            }
        }

        private void HandleWebSocketConnection(NetworkStream stream)
        {
            Debug.Log("[KspMissionControl] WebSocket connection established.");
            stream.ReadTimeout = Timeout.Infinite;
            byte[] buffer = new byte[4096];

            lock (connectedClients)
                connectedClients.Add(stream);

            try
            {
                while (running)
                {
                    try
                    {
                        int bytesRead = stream.Read(buffer, 0, buffer.Length);
                        if (bytesRead == 0)
                            break;

                        int offset = 0;
                        while (offset < bytesRead)
                        {
                            int consumed;
                            WebSocketFrame frame = WebSocketFrame.FromBytes(buffer, offset, bytesRead - offset, out consumed);
                            if (frame == null)
                                break;
                            offset += consumed;

                            switch (frame.OpCode)
                            {
                                case OpCode.Text:
                                    string message = Encoding.UTF8.GetString(frame.Payload);
                                    Debug.Log("[KspMissionControl] Received: " + message);
                                    lock (commandLock)
                                        commandQueue.Enqueue(message);
                                    break;
                                case OpCode.Ping:
                                    byte[] pong = new WebSocketFrame(OpCode.Pong, frame.Payload).ToBytes();
                                    stream.Write(pong, 0, pong.Length);
                                    break;
                                case OpCode.Close:
                                    byte[] close = new WebSocketFrame(OpCode.Close, new byte[0]).ToBytes();
                                    stream.Write(close, 0, close.Length);
                                    return;
                            }
                        }
                    }
                    catch (IOException)
                    {
                        break;
                    }
                }
            }
            finally
            {
                lock (connectedClients)
                    connectedClients.Remove(stream);
            }
            Debug.Log("[KspMissionControl] WebSocket connection closed.");
        }
    }
}
