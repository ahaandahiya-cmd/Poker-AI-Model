using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Tellbook
{
    internal sealed class RoomRequest
    {
        public string Code,Token,Command,History;
        public int Hand,Choice;
    }
    internal sealed class RoomReply { public string Error; public RoomState State; }
    internal sealed class RoomServer : IDisposable
    {
        readonly TcpListener listener;
        readonly Func<RoomRequest,RoomReply> handle;
        volatile bool stopped;
        public int Port { get { return ((IPEndPoint)listener.LocalEndpoint).Port; } }
        public RoomServer(Func<RoomRequest,RoomReply> handler)
        {
            handle=handler; listener=new TcpListener(IPAddress.Any,0); listener.Start(8);
            new Thread(Listen){IsBackground=true,Name="Tellbook LAN table"}.Start();
        }
        internal static string Secret()
        {
            byte[] bytes=new byte[12]; using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-","");
        }
        internal static string ReadFrame(Stream s)
        {
            byte[] buffer=new byte[8192]; int used=0;
            while(used<buffer.Length)
            {
                int b=s.ReadByte(); if(b<0) throw new EndOfStreamException();
                if(b==10) return Encoding.UTF8.GetString(buffer,0,used);
                buffer[used++]=(byte)b;
            }
            throw new InvalidDataException("Room message is too large.");
        }
        static void Send(Stream s,object value)
        { byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(value)+"\n"); s.Write(data,0,data.Length); }
        void Listen()
        {
            while(!stopped)
            {
                try
                {
                    using(TcpClient client=listener.AcceptTcpClient())
                    using(NetworkStream stream=client.GetStream())
                    {
                        stream.ReadTimeout=2400; stream.WriteTimeout=2400;
                        RoomRequest req=new JavaScriptSerializer().Deserialize<RoomRequest>(ReadFrame(stream));
                        if(!stopped && req!=null) Send(stream,handle(req));
                    }
                }
                catch(Exception) { if(stopped) return; }
            }
        }
        internal static RoomReply Exchange(string host,int port,RoomRequest req)
        {
            using(TcpClient client=new TcpClient())
            {
                IAsyncResult connect=client.BeginConnect(host,port,null,null);
                using(connect.AsyncWaitHandle) { if(!connect.AsyncWaitHandle.WaitOne(2200)) throw new IOException("Host did not respond."); }
                client.EndConnect(connect);
                using(NetworkStream s=client.GetStream())
                {
                    s.ReadTimeout=3000; s.WriteTimeout=2200; Send(s,req);
                    return new JavaScriptSerializer().Deserialize<RoomReply>(ReadFrame(s));
                }
            }
        }
        public void Dispose() { stopped=true; listener.Stop(); }
    }
    internal sealed class RoomSession
    {
        public readonly GroupHand Game;
        public readonly string Code=RoomServer.Secret().Substring(0,12);
        string guest;
        readonly Action save;
        public RoomSession(GroupHand game,Action saveModel) { Game=game; save=saveModel; }
        public bool Connected { get { return guest!=null; } }
        public bool Act(int seat,int move)
        {
            if(!Game.Move(seat,move)) return false;
            Advance(); return true;
        }
        public void Advance()
        {
            Game.Computer(); if(Game.Ended && Game.HasAI) save();
        }
        public RoomReply Request(RoomRequest request)
        {
            if(request.Code!=Code || request.Token==null || request.Token.Length!=24)
                return new RoomReply{Error="Check the invitation code."};
            if(guest==null && request.Command=="join") guest=request.Token;
            if(guest!=request.Token) return new RoomReply{Error="This seat is reserved."};
            if(request.Command=="move" && request.Hand==Game.Number && request.History==Game.State(1,false).History)
                Act(1,request.Choice);
            return new RoomReply{State=Game.State(1,true)};
        }
    }
}
