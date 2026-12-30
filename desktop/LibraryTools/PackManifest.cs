using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Relay
{
    // JavaScriptSerializer can discard an earlier field before it binds a
    // case-insensitive property. Check names on the original JSON instead.
    // Leave numbers, values and legacy field defaults to the existing reader.
    internal static class PackManifest
    {
        internal static void Validate(string json){
            if(String.IsNullOrEmpty(json)||json.Length>16*1024*1024)throw Invalid();
            new Reader(json).Read();
        }
        static InvalidDataException Invalid()=>new InvalidDataException("Invalid board manifest.");

        sealed class Reader
        {
            readonly string text;
            int pos;
            internal Reader(string text){this.text=text;}
            char Current=>pos<text.Length?text[pos]:'\0';
            bool Take(char c){
                if(Current!=c)return false;
                ++pos;return true;
            }
            void Space(){
                while(Current==' '||Current=='\t'||Current=='\r'||Current=='\n')++pos;
            }
            internal void Read(){
                Take('\ufeff');Space();
                if(Current!='{')throw Invalid();
                Value(0);Space();
                if(pos!=text.Length)throw Invalid();
            }
            void Value(int depth){
                Space();
                // Match the existing serializer's default recursion bound.
                if(depth>=100)throw Invalid();
                if(Take('{')){
                    Space();
                    if(Take('}'))return;
                    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    do{
                        Space();
                        if(!names.Add(Quoted(true)))
                            throw new InvalidDataException("Duplicate field in board manifest.");
                        Space();
                        if(!Take(':'))throw Invalid();
                        Value(depth+1);Space();
                    }while(Take(','));
                    if(!Take('}'))throw Invalid();
                }else if(Take('[')){
                    Space();
                    if(Take(']'))return;
                    do{Value(depth+1);Space();}while(Take(','));
                    if(!Take(']'))throw Invalid();
                }else if(Current=='"')Quoted(false);
                else if(Current=='t')Literal("true");
                else if(Current=='f')Literal("false");
                else if(Current=='n')Literal("null");
                else{
                    Take('-');
                    if(!Take('0'))Digits();
                    if(Take('.'))Digits();
                    if(Take('e')||Take('E')){
                        if(!Take('+'))Take('-');
                        Digits();
                    }
                }
            }
            void Digits(){
                int start=pos;
                while(Current>='0'&&Current<='9')++pos;
                if(pos==start)throw Invalid();
            }
            void Literal(string word){
                foreach(char c in word)if(!Take(c))throw Invalid();
            }
            // Only materialize property names. A long transcript needs no
            // additional string and no search for key-like text inside it.
            string Quoted(bool name){
                if(!Take('"'))throw Invalid();
                int start=pos;
                StringBuilder decoded=null;
                while(pos<text.Length){
                    char c=text[pos++];
                    if(c<' ')throw Invalid();
                    if(c=='"'){
                        if(!name)return null;
                        int count=pos-1-start;
                        return decoded==null?text.Substring(start,count):decoded.Append(text,start,count).ToString();
                    }
                    if(c!='\\')continue;
                    int length=pos-1-start;
                    char escaped=Escape();
                    if(name){
                        if(decoded==null)decoded=new StringBuilder();
                        decoded.Append(text,start,length).Append(escaped);
                    }
                    start=pos;
                }
                throw Invalid();
            }
            char Escape(){
                if(pos==text.Length)throw Invalid();
                char c=text[pos++];
                switch(c){
                    case '"':case '\\':case '/':return c;
                    case 'b':return '\b';
                    case 'f':return '\f';
                    case 'n':return '\n';
                    case 'r':return '\r';
                    case 't':return '\t';
                    case 'u':
                        int value=0;
                        for(int i=0;i<4;i++){
                            char digit=Current;
                            value*=16;
                            if(digit>='0'&&digit<='9')value+=digit-'0';
                            else if(digit>='a'&&digit<='f')value+=digit-'a'+10;
                            else if(digit>='A'&&digit<='F')value+=digit-'A'+10;
                            else throw Invalid();
                            ++pos;
                        }
                        return (char)value;
                    default:throw Invalid();
                }
            }
        }
    }
}
