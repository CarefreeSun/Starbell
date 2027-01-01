using System;
using System.Text.RegularExpressions;

namespace Starbell {
public partial class Board {
    // A reply already in flight may still be displayed after a reset. It must
    // not repopulate either the next request's context or long-term memory.
    int historyVersion;
    internal void ResetMemoryHistory(){historyVersion++;history.Clear();}
}
public partial class Host {
    internal void ResetMemoryContext(){
        if(Quick!=null)Quick.ResetHistory();
        if(Panel!=null)Panel.ResetMemoryHistory();
    }
    internal bool MemoryCommand(string question,out string response,out bool saved){
        response="";saved=false;
        string q=question.Trim();
        var keep=Regex.Match(q,@"^(?:请|请帮我|帮我)?(?:长期)?记住(?:这件事|这一点|这条)?[：:\s]*(?<text>.+)$",RegexOptions.Singleline);
        if(!keep.Success||q.EndsWith("?")||q.EndsWith("？")||q.StartsWith("记住了"))return false;
        string body=keep.Groups["text"].Value.Trim();
        if(!D.Remember){response="持久记忆已关闭，请在「长期记忆」中开启。";return true;}
        if(body.Length>2000){response="这条内容超过 2000 字，请精简后再记住。";return true;}
        bool preference=Regex.IsMatch(body,@"^(?:我的偏好|我喜欢|我偏好|我的习惯|我希望你|以后请|今后请|回答时|偏好[：:])");
        saved=Mem.Write(body,preference);
        response=saved?(preference?"已置顶为偏好。":"已写入长期记忆。"):"没有保存。"+Mem.Status;
        return true;
    }
    internal bool MemoryLookup(string q){
        var match=Regex.Match(q,@"^(?:请|帮我)?(?:打开|查看|管理|搜索|删除|忘记|清空)(?:我的|全部|所有)?(?:长期|持久)?记忆[：:\s]*(.*)$");
        if(!match.Success)return false;
        Open(8);Panel.OpenMemory(match.Groups[1].Value.TrimEnd('。','！','!'));return true;
    }
    internal static bool RecallQuestion(string q){
        return Regex.IsMatch(q,@"^(?:你还记得|还记得|你记得|回忆一下|回顾一下|我上次|上次我们|我们上次|我之前|我的偏好是|我最近|我的日程|记忆中|根据我的记忆|今天有哪些|明天有哪些|今天有什么|明天有什么)")&&
            !Regex.IsMatch(q,@"提醒我|帮我(?:记录|添加|保存|检索|搜索|找|查)|新建|请检索|请查找|分析网址|记笔记|归档到|开始专注|https?://",RegexOptions.IgnoreCase);
    }
}
}
