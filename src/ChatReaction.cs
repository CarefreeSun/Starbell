using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Starbell {
// Input and output are separated deliberately. Model-selected reactions are
// cosmetic. They cannot be interpreted as commands, poses or task receipts.
internal static class ChatReaction {
    static readonly Dictionary<string,Cue> options=new Dictionary<string,Cue>(StringComparer.Ordinal){
        {"neutral",Cue.None},{"hello",Cue.Hello},{"happy",Cue.Happy},{"comfort",Cue.Comfort},
        {"rest",Cue.Rest},{"listen",Cue.Listen},{"encourage",Cue.Encourage},{"curious",Cue.Curious},{"shy",Cue.Shy}
    };
    internal static Cue? Decode(string value){
        Cue cue;
        return value!=null&&options.TryGetValue(value,out cue)?(Cue?)cue:null;
    }
    internal static object Schema(object fields){
        var properties=fields.GetType().GetProperties().ToDictionary(p=>p.Name,p=>p.GetValue(fields,null));
        properties.Add("reaction",Brain.Options(options.Keys.ToArray()));
        return new {type="object",properties=properties,required=properties.Keys.ToArray(),additionalProperties=false};
    }
    internal const string Instructions=
        " 你是桌面助手星铃。回答时结合本轮真实意图、当前分支前文和已提供的相关长期记忆，理解反话、否定、引用和情绪变化。"+
        "以当前表达为准，记忆只作背景。用合适的语气写 reply，同时为星铃此刻的回应选一个 reaction。"+
        "hello 眨眼问好，happy 开心摇摆、分享喜讯，comfort 温柔安慰受挫或疲惫的人，rest 闭眼道晚安，"+
        "listen 侧耳倾听，encourage 坚定点头打气，curious 好奇歪头，shy 害羞地回应夸奖，neutral 不做表情。"+
        "不要仅凭词语选动作。纯技术问答、翻译、引用、原样输出等用 neutral，除非确有需要回应的情绪。"+
        "严格遵守用户对正文格式的要求。reply 不要加入动作标签、舞台说明或内部字段。";
    internal const string RoutingInstructions=Instructions+" 只有 action 为 chat 才选表情。其他 action 必须用 neutral，动作选择不得影响任务判断。";
}

// A chat reply can hold text and one visual suggestion, never an action to run.
internal sealed class ChatReply {
    public string reply="",reaction="";
    internal static ChatReply Read(string raw){
        var value=Data.Json().Deserialize<ChatReply>(raw);
        if(value==null||String.IsNullOrWhiteSpace(value.reply))throw new InvalidDataException();
        return value;
    }
}
public static partial class Brain {
    internal static async Task<ChatReply> Express(Data d,List<Dictionary<string,string>> messages,CancellationToken ct,string memory){
        string raw=await Complete(d,WithMemory(messages,memory),ChatRules()+ChatReaction.Instructions,ct,
            ChatReaction.Schema(new {reply=new {type="string"}})).ConfigureAwait(false);
        return ChatReply.Read(raw);
    }
}
}
