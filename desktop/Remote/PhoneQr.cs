using System;
using System.Net;
using System.Windows;
using System.Windows.Media;

namespace Relay
{
    // QR Code Model 2 per ISO/IEC 18004. Version 2-L has one block with
    // 34 data and 10 correction codewords. Numeric HTTPS origins fit in byte
    // mode. Pairing codes, tokens and URL parameters never belong in the symbol.
    internal static class PhoneQr
    {
        const int N=25,Quiet=4,Data=34,Parity=10;

        internal static FrameworkElement Draw(string url){
            Uri uri;IPAddress ip;
            if(url==null||url.Length>32||!Uri.TryCreate(url,UriKind.Absolute,out uri)||
               !IPAddress.TryParse(uri.Host,out ip)||ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork||
               url!="https://"+ip+":"+uri.Port&&url!="https://"+ip+":"+uri.Port+"/")
                throw new ArgumentException("Expected a numeric HTTPS origin.",nameof(url));
            return new Symbol(Encode(url));
        }

        sealed class Symbol:FrameworkElement
        {
            readonly bool[,] grid;
            internal Symbol(bool[,] modules){
                grid=modules;Width=Height=168;
                RenderOptions.SetEdgeMode(this,EdgeMode.Aliased);
            }
            protected override void OnRender(DrawingContext dc){
                double cell=Math.Min(ActualWidth,ActualHeight)/(N+2*Quiet);
                dc.DrawRectangle(Brushes.White,null,new Rect(RenderSize));
                for(int y=0;y<N;y++){
                    for(int x=0;x<N;){
                        if(!grid[y,x]){x++;continue;}
                        int start=x;
                        while(x<N&&grid[y,x])x++;
                        dc.DrawRectangle(Brushes.Black,null,new Rect((start+Quiet)*cell,(y+Quiet)*cell,(x-start)*cell,cell));
                    }
                }
            }
        }

        // Reed-Solomon over GF(256), primitive polynomial x^8+x^4+x^3+x^2+1.
        static int Product(int x,int y){
            int result=0;
            while(y!=0){
                if((y&1)!=0)result^=x;
                y>>=1;x<<=1;
                if(x>=256)x^=0x11d;
            }
            return result;
        }
        static int[] Codewords(string url){
            var words=new int[Data+Parity];
            int pos=0;
            void Append(int bits,int count){
                for(int i=count-1;i>=0;i--,pos++)words[pos/8]|=((bits>>i)&1)<<(7-pos%8);
            }
            Append(4,4);Append(url.Length,8);
            foreach(char c in url)Append(c,8);
            Append(0,4);
            for(int i=pos/8;i<Data;i++)words[i]=(i-pos/8)%2==0?0xec:0x11;
            var divisor=new int[Parity+1];divisor[0]=1;
            int root=1;
            for(int k=0;k<Parity;k++){
                for(int j=k+1;j>0;j--)divisor[j]^=Product(divisor[j-1],root);
                root=Product(root,2);
            }
            var remainder=(int[])words.Clone();
            for(int i=0;i<Data;i++)
                for(int j=1;j<=Parity;j++)remainder[i+j]^=Product(remainder[i],divisor[j]);
            Array.Copy(remainder,Data,words,Data,Parity);
            return words;
        }

        static bool[,] Encode(string url){
            var words=Codewords(url);
            var fixedCell=new bool[N,N];
            var grid=new bool[N,N];
            void Set(int x,int y,bool dark){fixedCell[y,x]=true;grid[y,x]=dark;}
            void Target(int x,int y,int radius){
                for(int j=-radius;j<=radius;j++)for(int i=-radius;i<=radius;i++){
                    if(x+i<0||x+i>=N||y+j<0||y+j>=N)continue;
                    int r=Math.Max(Math.Abs(i),Math.Abs(j));
                    Set(x+i,y+j,radius==4?r!=4&&r!=2:r!=1);
                }
            }
            for(int i=0;i<N;i++){Set(i,6,i%2==0);Set(6,i,i%2==0);}
            Target(3,3,4);Target(N-4,3,4);Target(3,N-4,4);
            Target(18,18,2);
            void Format(int mask){
                int value=8|mask,rem=value; // Error correction L = 01.
                for(int i=0;i<10;i++)rem=(rem<<1)^((rem&512)!=0?0x537:0);
                int encoded=((value<<10)|rem)^0x5412;
                bool Bit(int i)=>(encoded&(1<<i))!=0;
                for(int i=0;i<6;i++)Set(8,i,Bit(i));
                Set(8,7,Bit(6));Set(8,8,Bit(7));Set(7,8,Bit(8));
                for(int i=9;i<15;i++)Set(14-i,8,Bit(i));
                for(int i=0;i<8;i++)Set(N-1-i,8,Bit(i));
                for(int i=8;i<15;i++)Set(8,N-15+i,Bit(i));
                Set(8,N-8,true);
            }
            Format(0);
            bool[,] best=null;
            int lowest=int.MaxValue;
            for(int mask=0;mask<8;mask++){
                Format(mask);
                int bit=0;
                bool upward=true;
                for(int col=N-1;col>0;col-=2){
                    if(col==6)col--;
                    for(int row=0;row<N;row++)for(int offset=0;offset<2;offset++){
                        int x=col-offset,y=upward?N-1-row:row;
                        if(fixedCell[y,x])continue;
                        // Version 2 has seven trailing zero bits, also masked.
                        bool data=bit<8*words.Length&&(words[bit/8]&(128>>(bit%8)))!=0;
                        grid[y,x]=data^Mask(mask,x,y);bit++;
                    }
                    upward=!upward;
                }
                int score=Penalty(grid);
                if(score<lowest){lowest=score;best=(bool[,])grid.Clone();}
            }
            return best;
        }
        static bool Mask(int mask,int x,int y){
            switch(mask){
                case 0:return (x+y)%2==0;
                case 1:return y%2==0;
                case 2:return x%3==0;
                case 3:return (x+y)%3==0;
                case 4:return (y/2+x/3)%2==0;
                case 5:return x*y%2+x*y%3==0;
                case 6:return (x*y%2+x*y%3)%2==0;
                default:return ((x+y)%2+x*y%3)%2==0;
            }
        }
        // Prefer short runs, few solid squares, no finder-like stripes and
        // close to half the symbol dark. Include the white border for stripes.
        static int Penalty(bool[,] grid){
            int dark=0,score=0;
            for(int y=0;y<N;y++)for(int x=0;x<N;x++){
                bool bit=grid[y,x];
                if(bit)dark++;
                if(x>0&&y>0&&bit==grid[y-1,x]&&bit==grid[y,x-1]&&bit==grid[y-1,x-1])score+=3;
            }
            for(int axis=0;axis<2;axis++)for(int i=0;i<N;i++){
                int run=0,pattern=0;bool last=false;
                for(int j=0;j<N+Quiet;j++){
                    bool bit=j<N&&(axis==0?grid[i,j]:grid[j,i]);
                    pattern=((pattern<<1)|(bit?1:0))&2047;
                    if(pattern==0x5d0||pattern==0x05d)score+=40;
                    if(j>=N)continue;
                    run=bit==last?run+1:1;last=bit;
                    score+=run==5?3:run>5?1:0;
                }
            }
            return score+10*(Math.Abs(20*dark-10*N*N)/(N*N));
        }
    }
}
