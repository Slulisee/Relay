using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Relay
{
    // One session per listener. Local Stream Deck tokens can never authenticate here.
    internal sealed class PhoneSession : IDisposable
    {
        internal const int Port=47633;
        internal readonly string Host,Address,Fingerprint;
        internal readonly X509Certificate2 Certificate;
        readonly IPAddress bind,mask;
        readonly object gate=new object();
        readonly Stopwatch clock=new Stopwatch();
        string code,peer,client;
        int mistakes,requests,reserve;
        long last,period;
        bool revoked,disposed;
        internal bool Paired {get{lock(gate)return peer!=null&&!ExpiredLocked();}}
        internal bool Expired {get{lock(gate)return ExpiredLocked();}}
        internal string Code {get{lock(gate)return ExpiredLocked()?"":code;}}
        internal int Seconds {get{return Math.Max(0,120-(int)(clock.ElapsedMilliseconds/1000));}}
        bool ExpiredLocked(){
            long now=clock.ElapsedMilliseconds;
            return revoked||mistakes>=5||now>=8*60*60*1000||now-last>=120000;
        }
        internal static bool Private(IPAddress ip){
            if(ip==null||ip.AddressFamily!=AddressFamily.InterNetwork)return false;
            var a=ip.GetAddressBytes();
            return a[0]==10||a[0]==172&&a[1]>=16&&a[1]<32||a[0]==192&&a[1]==168;
        }
        internal static IEnumerable<UnicastIPAddressInformation> Addresses(){
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
                if(nic.OperationalStatus!=OperationalStatus.Up||
                   (nic.NetworkInterfaceType!=NetworkInterfaceType.Ethernet&&nic.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211))continue;
                foreach(var a in nic.GetIPProperties().UnicastAddresses)
                    if(Private(a.Address)&&a.IPv4Mask!=null&&!a.IPv4Mask.Equals(IPAddress.Any))yield return a;
            }
        }
        internal bool Near(IPAddress ip){
            if(IPAddress.IsLoopback(bind))return bind.Equals(ip);
            if(!Private(ip))return false;
            var a=ip.GetAddressBytes();var b=bind.GetAddressBytes();var m=mask.GetAddressBytes();
            for(int i=0;i<4;i++)if((a[i]&m[i])!=(b[i]&m[i]))return false;
            return true;
        }
        internal bool CanOpen(IPAddress ip,bool simulation){
            lock(gate)return bind.Equals(ip)&&simulation==IPAddress.Loopback.Equals(ip)&&!ExpiredLocked()&&peer==null;
        }
        internal PhoneSession(IPAddress ip,bool simulation){
            bind=ip;
            if(simulation){
                if(!IPAddress.Loopback.Equals(ip))throw new ArgumentException("Simulation requires loopback.");
            }else{
                var a=Addresses().FirstOrDefault(n=>n.Address.Equals(ip));
                if(a==null)throw new ArgumentException("Select a private address.");
                mask=a.IPv4Mask;
            }
            Host=ip+":"+Port.ToString(CultureInfo.InvariantCulture);
            Address="https://"+Host;
            // Each session owns a new server identity. No root or trusted cert is installed.
            using(var rsa=new RSACng(2048)){
                var req=new CertificateRequest("CN="+ip,rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
                var names=new SubjectAlternativeNameBuilder();names.AddIpAddress(ip);
                req.CertificateExtensions.Add(names.Build());
                req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
                req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new Oid("1.3.6.1.5.5.7.3.1")},false));
                var now=DateTimeOffset.UtcNow;
                using(var temp=req.CreateSelfSigned(now.AddMinutes(-5),now.AddHours(9))){
                    // SChannel in .NET Framework requires a user key container. Import without
                    // PersistKeySet so Windows removes it when the last cert handle closes.
                    var pfx=temp.Export(X509ContentType.Pfx);
                    try{Certificate=new X509Certificate2(pfx);}
                    finally{Array.Clear(pfx,0,pfx.Length);}
                }
            }
            try{
                using(var sha=SHA256.Create())Fingerprint=BitConverter.ToString(sha.ComputeHash(Certificate.RawData)).Replace("-","");
                var bytes=new byte[4];
                using(var rng=RandomNumberGenerator.Create()){
                    uint value;
                    do{rng.GetBytes(bytes);value=BitConverter.ToUInt32(bytes,0);}while(value>=4200000000U);
                    code=(value%100000000).ToString("D8",CultureInfo.InvariantCulture);
                }
                clock.Start();
            }catch{Certificate.Dispose();throw;}
        }
        internal bool Pair(string from,string id,string attempt){
            lock(gate){
                if(ExpiredLocked()||peer!=null)return false;
                if(attempt==null||attempt.Length!=8)return false;
                int diff=0;
                for(int i=0;i<8;i++)diff|=attempt[i]^code[i];
                if(diff!=0){mistakes++;return false;}
                peer=from;client=id;code="";last=clock.ElapsedMilliseconds;
                return true;
            }
        }
        internal bool Check(string from,string id,bool count)=>Check(from,id,count,out _);
        internal bool Check(string from,string id,bool count,out bool limited,bool release=false){
            lock(gate){
                limited=false;
                if(ExpiredLocked()||peer==null||from!=peer||id!=client)return false;
                if(!count)return true;
                var now=clock.ElapsedMilliseconds;
                if(now-period>=1000){period=now;requests=reserve=0;}
                // Keep a small, finite allowance for stopping a sound during a burst.
                if(requests<40)requests++;
                else if(release&&reserve<8)reserve++;
                else{limited=true;return false;}
                last=now;return true;
            }
        }
        internal void Revoke(){lock(gate){revoked=true;code="";}}
        public void Dispose(){
            lock(gate){
                if(disposed)return;
                disposed=revoked=true;code="";
            }
            Certificate.Dispose();
        }
    }
}
