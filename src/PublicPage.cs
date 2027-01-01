using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Starbell {
internal sealed class PublicPage {
    public string Title="",Url="",Body="";
    const int ByteLimit=3*1024*1024, TextLimit=24000;
    const string Invalid="请填写公开的 HTTP 或 HTTPS 网址，不支持内网地址、私密令牌或非标准端口。";
    const string TooLarge="网页超过 3 MB，请改用文章详情页或摘要页。";
    const string TooShort="未提取到足够正文。请确认页面可公开阅读，无需登录或运行脚本。";
    const RegexOptions Options=RegexOptions.Singleline|RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly TimeSpan PatternLimit=TimeSpan.FromMilliseconds(400);

    internal static bool PublicAddress(IPAddress ip){
        byte[] b=ip.GetAddressBytes();
        if(ip.AddressFamily==AddressFamily.InterNetworkV6){
            if(ip.IsIPv4MappedToIPv6)return PublicAddress(ip.MapToIPv4());
            // Global unicast only, excluding special-use, 6to4 and documentation prefixes.
            return (b[0]&224)==32&&!(b[0]==32&&(b[1]==2||
                (b[1]==1&&(b[2]<2||b[2]==13&&b[3]==184))))&&!(b[0]==63&&b[1]==255&&b[2]<16);
        }
        return b[0]>0&&b[0]<224&&b[0]!=10&&b[0]!=127&&
            !(b[0]==100&&b[1]>=64&&b[1]<=127)&&!(b[0]==169&&b[1]==254)&&
            !(b[0]==172&&b[1]>=16&&b[1]<=31)&&
            !(b[0]==192&&(b[1]==168||b[1]==0&&(b[2]==0||b[2]==2)||b[1]==88&&b[2]==99))&&
            !(b[0]==198&&(b[1]==18||b[1]==19||b[1]==51&&b[2]==100))&&
            !(b[0]==203&&b[1]==0&&b[2]==113);
    }
    public static bool ValidUrl(string url){
        Uri u;
        if(string.IsNullOrWhiteSpace(url)||url.Length>4096||url.Any(Char.IsControl)||url.Contains("\\")||
           !Uri.TryCreate(url,UriKind.Absolute,out u)||(u.Scheme!="https"&&u.Scheme!="http")||
           !u.IsDefaultPort||u.UserInfo!=""||u.IsLoopback)return false;
        if(Regex.IsMatch(Uri.UnescapeDataString(u.Query),@"[?&;](?:access_token|id_token|token|password|passwd|secret|api_?key|auth|signature|sig|x-amz-signature|x-goog-signature)=",Options))return false;
        string name=u.DnsSafeHost.TrimEnd('.');
        IPAddress ip;
        if(IPAddress.TryParse(name,out ip))return PublicAddress(ip);
        return u.HostNameType==UriHostNameType.Dns&&name.Contains(".")&&
            !Regex.IsMatch(name,@"(?:^|\.)(?:localhost|local|lan|corp|home|internal|localdomain|arpa|onion|invalid|test|example)$",Options);
    }

    static Uri Target(string url){
        if(!ValidUrl(url))throw new ApplicationException(Invalid);
        var u=new UriBuilder(url){Fragment=""};
        if(Regex.IsMatch(u.Host,@"^(?:www\.|export\.)?arxiv\.org$",Options)&&u.Path.StartsWith("/pdf/",StringComparison.OrdinalIgnoreCase)){
            u.Scheme="https";u.Port=-1;u.Host="arxiv.org";
            u.Path="/abs/"+Regex.Replace(u.Path.Substring(5),@"\.pdf$","",Options);
        }
        return u.Uri;
    }
    public static async Task<PublicPage> Read(string url,CancellationToken ct){
        using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            deadline.CancelAfter(TimeSpan.FromSeconds(26));
            var token=deadline.Token;
            try{
                var work=Task.Run(()=>Fetch(Target(url),token),token);
                // DNS or proxy discovery can outlive cancellation on .NET Framework.
                if(await Task.WhenAny(work,Task.Delay(Timeout.Infinite,token)).ConfigureAwait(false)!=work)
                    token.ThrowIfCancellationRequested();
                return await work.ConfigureAwait(false);
            }catch(Exception ex){
                ct.ThrowIfCancellationRequested();
                if(deadline.IsCancellationRequested)throw new ApplicationException("读取网页超时，请稍后再试。");
                if(ex is ApplicationException)throw;
                if(ex is RegexMatchTimeoutException)throw new ApplicationException("页面结构过于复杂，请使用文章详情页。");
                throw new ApplicationException("无法读取公开网页，请检查地址、网络和代理。");
            }finally{deadline.Cancel();}
        }
    }
    static async Task<PublicPage> Fetch(Uri u,CancellationToken ct){
        for(int n=0;n<=5;n++){
            ct.ThrowIfCancellationRequested();
            var ips=await Dns.GetHostAddressesAsync(u.DnsSafeHost).ConfigureAwait(false);
            if(ips.Length==0||ips.Any(ip=>!PublicAddress(ip)))throw new ApplicationException(Invalid);
            ct.ThrowIfCancellationRequested();
            var proxy=WebRequest.DefaultWebProxy;
            var relay=proxy==null||proxy.IsBypassed(u)?null:proxy.GetProxy(u);
            if(relay==u)relay=null;
            // Pin a validated address for direct connections. A configured system
            // proxy resolves the hostname itself. Do not transfer browser cookies,
            // application secrets or ambient Windows credentials to either server.
            var address=ips.FirstOrDefault(i=>i.AddressFamily==AddressFamily.InterNetwork)??ips[0];
            var endpoint=relay==null?new UriBuilder(u){Host=address.ToString()}.Uri:u;
            using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,
                UseDefaultCredentials=false,UseProxy=relay!=null,Proxy=relay==null?null:new WebProxy(relay),
                AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate})
            using(var client=new HttpClient(handler))
            using(var req=new HttpRequestMessage(HttpMethod.Get,endpoint)){
                req.Headers.Host=u.Authority;
                req.Headers.UserAgent.ParseAdd("Starbell/1.0 (Desktop Research Reader)");
                req.Headers.Accept.ParseAdd("text/html, application/xhtml+xml, text/plain");
                using(var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false)){
                    int status=(int)response.StatusCode;
                    if(status==301||status==302||status==303||status==307||status==308){
                        Uri location=response.Headers.Location;
                        if(location==null)throw new ApplicationException("网站未提供可用的跳转地址。");
                        Uri next=Target(new Uri(u,location).AbsoluteUri);
                        if(u.Scheme=="https"&&next.Scheme=="http")throw new ApplicationException("网站跳转到未加密地址，请直接提供安全网址。");
                        u=next;continue;
                    }
                    if(!response.IsSuccessStatusCode)throw new ApplicationException("网页返回 HTTP "+status+"，请改用可公开访问的正文或摘要页。");
                    var h=response.Content.Headers;
                    var type=h.ContentType;
                    if(type==null||!Regex.IsMatch(type.MediaType,@"^(text/html|application/xhtml\+xml|text/plain)$",Options))
                        throw new ApplicationException("请提供 HTML 网页或纯文本链接。PDF 请改用论文摘要页。");
                    if(h.ContentLength>ByteLimit)throw new ApplicationException(TooLarge);
                    using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using(ct.Register(()=>stream.Dispose()))
                    using(var output=new MemoryStream()){
                        var buffer=new byte[16384];int count;
                        while((count=await stream.ReadAsync(buffer,0,buffer.Length,ct).ConfigureAwait(false))>0){
                            if(output.Length+count>ByteLimit)throw new ApplicationException(TooLarge);
                            output.Write(buffer,0,count);
                        }
                        ct.ThrowIfCancellationRequested();
                        string body=Decode(output.ToArray(),type.CharSet);
                        if(type.MediaType.Equals("text/plain",StringComparison.OrdinalIgnoreCase))body=WebUtility.HtmlEncode(body);
                        return Parse(u.AbsoluteUri,body);
                    }
                }
            }
        }
        throw new ApplicationException("网页跳转次数过多，请使用最终文章地址。");
    }

    static string Decode(byte[] bytes,string charset){
        string head=Encoding.ASCII.GetString(bytes,0,Math.Min(8192,bytes.Length));
        string label=Regex.Match(head,@"<meta\b[^>]{0,600}?\bcharset\s*=\s*[""']?\s*([\w.-]+)",Options,PatternLimit).Groups[1].Value;
        if(label=="")label=(charset??"").Trim(' ','"','\'');
        Encoding enc=Encoding.UTF8;
        if(Regex.IsMatch(label,@"^(gbk|gb2312|gb18030|x-gbk)$",Options))label="gb18030";
        if(label.Length>0&&label.Length<48)try{enc=Encoding.GetEncoding(label);}catch(ArgumentException){}
        using(var reader=new StreamReader(new MemoryStream(bytes),enc,true))return reader.ReadToEnd();
    }
    static string Strip(string s,string pattern,string replacement){
        return Regex.Replace(s,pattern,replacement,Options,PatternLimit);
    }
    static string Text(string html){
        string raw=Strip(html,@"</?(?:p|li|h[1-6]|br|div|section|tr|blockquote)\b[^>]{0,4096}>","\n");
        raw=WebUtility.HtmlDecode(Strip(raw,@"<[/!?a-z][^>]{0,8192}>"," "));
        return Strip(Strip(raw,@"[^\S\n]+"," "),@" ?\n\s*","\n").Trim();
    }
    static string Limit(string input,int size){
        if(input.Length<=size)return input;
        int stop=size-1;
        return input.Substring(0,Char.IsHighSurrogate(input[stop-1])?stop-1:stop).TrimEnd()+"…";
    }
    public static PublicPage Parse(string url,string html){
        if(!ValidUrl(url))throw new ApplicationException(Invalid);
        if(String.IsNullOrWhiteSpace(html))throw new ApplicationException(TooShort);
        if(html.Length>ByteLimit)throw new ApplicationException(TooLarge);
        html=Strip(html,@"<!--.*?-->|<(script|style|noscript|svg|iframe|template|nav|aside|footer|form|button)\b[^>]*>.*?</\1\s*>"," ");
        string title=Text(Regex.Match(html,@"<title\b[^>]*>(.*?)</title\s*>",Options,PatternLimit).Groups[1].Value);
        string intro="",published="";
        var authors=new List<string>();
        foreach(Match m in Regex.Matches(html,@"<meta\b[^>]{0,8192}>",Options,PatternLimit)){
            string name="",value="";
            foreach(Match attr in Regex.Matches(m.Value,@"\s(name|property|content)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))",Options,PatternLimit)){
                string v=attr.Groups[2].Value+attr.Groups[3].Value+attr.Groups[4].Value;
                if(attr.Groups[1].Value.Equals("content",StringComparison.OrdinalIgnoreCase))value=Text(v);else name=v.ToLowerInvariant();
            }
            if(value=="")continue;
            if(name=="citation_author"&&authors.Count<12)authors.Add(Limit(value,90));
            if(name=="citation_date"||name=="citation_publication_date")published=Limit(value,40);
            if(name=="citation_title"||name=="og:title"&&title=="")title=value;
            if(name=="citation_abstract"||(name=="description"||name=="og:description")&&intro=="")intro=value;
        }
        var core=Regex.Match(html,@"<(article|main)\b[^>]*>(.*?)</\1\s*>",Options,PatternLimit);
        string main=core.Success?Text(core.Groups[2].Value):"";
        if(main.Length<70)main=Text(Strip(html,@"<(head|header)\b[^>]*>.*?</\1\s*>"," "));
        if(title=="")title=Text(Regex.Match(html,@"<h1\b[^>]*>(.*?)</h1\s*>",Options,PatternLimit).Groups[1].Value);
        if(title=="")title=new Uri(url).Host;
        if(Regex.IsMatch(title,@"^(?:just a moment|access denied|attention required|sign in|log in|robot check|验证码|人机验证|用户登录)\b",Options))
            throw new ApplicationException(TooShort);
        if(intro.Length>20&&!main.Contains(intro))main=intro+"\n\n"+main;
        if(Regex.IsMatch(url,@"^https?://(?:www\.|export\.)?arxiv\.org/abs/",Options)){
            var abs=Regex.Match(html,@"<blockquote\b[^>]*?\babstract\b[^>]*>(.*?)</blockquote\s*>",Options,PatternLimit);
            if(abs.Success)main=Text(abs.Groups[1].Value);else if(intro.Length>80)main=intro;
        }
        if(main.Trim().Length<60||main.Where(Char.IsLetterOrDigit).Take(32).Count()<32)
            throw new ApplicationException(TooShort);
        if(published!="")main=published+"\n"+main;
        if(authors.Count>0)main=String.Join(", ",authors)+"\n"+main;
        return new PublicPage{Title=Limit(title,200),Body=Limit(main.Trim(),TextLimit),Url=url};
    }
}
}