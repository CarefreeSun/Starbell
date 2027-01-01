using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Starbell {
public partial class Board {
    // Keep both drafts alive when navigating away or receiving an AI result.
    StackPanel memoryPane,memoryRows;
    TextBox memoryQuery,memoryDraft,memoryCorrection;
    ComboBox memoryKind;
    CheckBox memoryMaster,memoryRecall,memoryChats,memoryAuto,memoryPreference;
    TextBlock memoryNotice,memoryStatus,memoryCount,memoryEditor;
    Button memoryOrganize,memoryCancel,memorySubmit,memoryDiscard,memoryClear;
    string memoryEditing,memoryOriginal;
    int memoryPage;
    bool memoryFilling;

    internal void OpenMemory(string filter){
        Open(8);
        memoryFilling=true;
        memoryQuery.Text=filter??"";memoryKind.SelectedIndex=0;memoryPage=0;
        memoryFilling=false;ListMemories();
        if(memoryQuery.Text.Length>0)memoryQuery.BringIntoView();
    }
    void MemoryDesk(){
        if(memoryPane==null)BuildMemoryPane();
        Add(memoryPane,0);MemoryChanged();
    }
    void ChangeMemoryOption(){
        H.Save();H.MemoryOptionsChanged();
    }
    void BuildMemoryPane(){
        memoryMaster=Switch("持久记忆",D.Remember,x=>{D.Remember=x;ChangeMemoryOption();});
        memoryRecall=Switch("跨功能回忆",D.RecallMemory,x=>{D.RecallMemory=x;ChangeMemoryOption();});
        memoryChats=Switch("保存对话",D.RememberChats,x=>{D.RememberChats=x;ChangeMemoryOption();});
        memoryAuto=Switch("AI 自动压缩",D.AutoCompress,x=>{D.AutoCompress=x;ChangeMemoryOption();});
        memoryMaster.ToolTip="关闭后暂停新增、回忆和 AI 整理，保留已有记忆。";
        memoryChats.ToolTip="仅保存你的输入摘录，不记录 AI 回复。";
        memoryRecall.ToolTip="按当前问题匹配相关记忆，作为 AI 的参考资料。";
        memoryAuto.ToolTip="仅自动整理新增记忆。旧资料可手动整理。";
        var flags=new UniformGrid{Rows=1,Columns=4};
        foreach(var c in new[]{memoryMaster,memoryRecall,memoryChats,memoryAuto})flags.Children.Add(c);
        memoryNotice=T("",12,Muted);memoryNotice.LineHeight=19;
        memoryStatus=T("",13,Green);
        memoryOrganize=Btn("立即整理",()=>H.OrganizeMemory(),1);
        memoryOrganize.ToolTip="每次最多整理 8 条，包含尚未整理的旧资料。";
        memoryCancel=Btn("取消整理",()=>{H.Mem.Cancel();MemoryChanged();},3);
        var folder=Btn("本地目录",OpenMemoryFolder,5);folder.ToolTip=Storage.Folder;
        var settings=Card(Stack(flags,Gap(memoryNotice,11),
            Gap(Pair(Gap(memoryStatus,0,8),Row(memoryOrganize,memoryCancel,folder)),10)),"#E4F4EE",15);

        memoryEditor=T("手动记住",15,Ink,true);
        memoryPreference=Switch("置顶为偏好",false,x=>{});
        memoryDraft=Input("",59);memoryDraft.MaxLength=2000;
        memoryCorrection=Input("",84);memoryCorrection.MaxLength=2200;
        foreach(var box in new[]{memoryDraft,memoryCorrection}){
            box.ToolTip="Ctrl + Enter 保存。请勿填写密钥和密码。";
            box.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){
                    e.Handled=true;if(memorySubmit.IsEnabled)SubmitMemory();
                }
            };
            box.TextChanged+=(s,e)=>UpdateMemorySubmit();
        }
        memorySubmit=Btn("记住",SubmitMemory,1);
        memoryDiscard=Btn("取消更正",()=>{EndCorrection();MemoryChanged();});
        var editor=Card(Stack(Pair(memoryEditor,Row(memoryPreference,memoryDiscard)),
            Gap(Pair(Gap(Stack(memoryDraft,memoryCorrection),0,10),memorySubmit),8)),"White",14);
        memorySubmit.VerticalAlignment=VerticalAlignment.Center;

        memoryQuery=Input("",35,170);memoryQuery.MaxLength=150;
        memoryQuery.ToolTip="搜索标题、内容、标签或类别";
        memoryKind=Choices(108);
        memoryKind.SelectionChanged+=(s,e)=>{if(!memoryFilling){memoryPage=0;ListMemories();}};
        memoryQuery.TextChanged+=(s,e)=>{if(!memoryFilling){memoryPage=0;ListMemories();}};
        memoryClear=Btn("清空全部",()=>ForgetMemory(null),3);
        memoryRows=Stack();memoryCount=T("",16,Ink,true);
        var filters=Pair(memoryCount,Row(memoryKind,Gap(T("搜索",13,Muted),0,7,0,12),Gap(memoryQuery,0,10),memoryClear));
        memoryPane=Stack(settings,Gap(editor,12),Gap(filters,16),
            Gap(T("删除或清空只影响记忆，原始日程、笔记和科研归档会保留。",12,Muted),7),memoryRows);
    }
    void OpenMemoryFolder(){
        try{
            Directory.CreateDirectory(Storage.Folder);
            System.Diagnostics.Process.Start("explorer.exe","\""+Storage.Folder+"\"");
        }catch{MessageBox.Show(this,"无法打开本地目录。\n"+Storage.Folder,"持久记忆");}
    }
    internal void MemoryChanged(){
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(MemoryChanged));return;}
        if(Current!=8||memoryPane==null||H.Mem==null)return;
        var book=H.Mem;
        int pending=book.Pending;
        subtitle.Text="待整理 "+pending+" 条   /   "+D.Model;
        memoryMaster.IsChecked=D.Remember;memoryRecall.IsChecked=D.RecallMemory;
        memoryChats.IsChecked=D.RememberChats;memoryAuto.IsChecked=D.AutoCompress;
        memoryRecall.IsEnabled=memoryChats.IsEnabled=memoryAuto.IsEnabled=D.Remember;
        memoryNotice.Text=D.Remember?
            "保存对话只记录你的输入摘录。跨功能回忆会把相关记忆提供给 AI。\n自动压缩会将新增的脱敏摘录分批提交给当前模型。立即整理也包含旧资料。两者均会产生费用。":
            "持久记忆已关闭。暂停新增、回忆和 AI 整理，不删除已有记忆。";
        int old=book.Cards.Count(c=>c.Pending&&c.Historical&&(D.RememberChats||!c.Id.StartsWith("chat:")));
        string counts=pending+" 条待整理"+(old>0?"，含 "+old+" 条旧资料":"");
        memoryStatus.Text=book.ReadOnly?"只读模式  "+book.Status:!string.IsNullOrWhiteSpace(book.Status)?book.Status:counts;
        memoryStatus.ToolTip=counts;
        memoryStatus.Foreground=B(book.ReadOnly?"#A03D32":Green);
        memoryOrganize.Visibility=book.Busy?Visibility.Collapsed:Visibility.Visible;
        memoryCancel.Visibility=book.Busy?Visibility.Visible:Visibility.Collapsed;
        memoryOrganize.IsEnabled=D.Remember&&!book.ReadOnly&&pending>0;
        memoryClear.IsEnabled=!book.ReadOnly&&book.Cards.Count>0;
        bool edit=memoryEditing!=null;
        memoryEditor.Text=edit?"更正记忆  ·  原始记录保持不变":"手动记住";
        memoryCorrection.Visibility=memoryDiscard.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
        memoryDraft.Visibility=memoryPreference.Visibility=edit?Visibility.Collapsed:Visibility.Visible;
        memoryDraft.IsEnabled=memoryPreference.IsEnabled=D.Remember&&!book.ReadOnly;
        memoryCorrection.IsReadOnly=!D.Remember||book.ReadOnly;
        if(edit&&!book.Cards.Any(c=>c.Id==memoryEditing))memoryEditor.Text="原记忆已移除，请复制要保留的文字";
        memorySubmit.Content=edit?"保存更正":"记住";UpdateMemorySubmit();
        var selected=memoryKind.SelectedItem as string??"全部类别";
        var categories=new[]{"全部类别","仅置顶","待整理"}.Concat(book.Cards.Select(c=>c.Kind)
            .Where(k=>!string.IsNullOrWhiteSpace(k)).OrderBy(k=>k)).Concat(new[]{selected}).Distinct().ToArray();
        if(!memoryKind.Items.Cast<string>().SequenceEqual(categories)){
            memoryFilling=true;memoryKind.ItemsSource=categories;memoryKind.SelectedItem=selected;memoryFilling=false;
        }
        ListMemories();
    }
    void UpdateMemorySubmit(){
        bool edit=memoryEditing!=null;
        memorySubmit.IsEnabled=!H.Mem.ReadOnly&&D.Remember&&(!edit||H.Mem.Cards.Any(c=>c.Id==memoryEditing))&&
            !String.IsNullOrWhiteSpace((edit?memoryCorrection:memoryDraft).Text);
    }
    void SubmitMemory(){
        bool edit=memoryEditing!=null;
        bool ok=edit?H.Mem.Edit(memoryEditing,memoryCorrection.Text.Trim()):
            H.Mem.Write(memoryDraft.Text.Trim(),memoryPreference.IsChecked==true);
        if(ok){
            if(edit){EndCorrection();H.ResetMemoryContext();}
            else{memoryDraft.Clear();memoryPreference.IsChecked=false;memoryPage=0;}
        }
        MemoryChanged();
    }
    void BeginCorrection(MemoryCard entry){
        if(memoryEditing!=entry.Id){
            if(memoryEditing!=null&&memoryCorrection.Text!=memoryOriginal&&
                MessageBox.Show(this,"放弃还没有保存的更正？","持久记忆",MessageBoxButton.YesNo,
                    MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            memoryEditing=entry.Id;
            string detail=string.IsNullOrWhiteSpace(entry.Text)?entry.Summary:entry.Text;
            // Source records often keep their subject outside the detail. Show
            // it too, while preserving every character of a full-length excerpt.
            string subject=(entry.Title??"").TrimEnd('…');
            if(subject.Length>0&&!detail.StartsWith(subject,StringComparison.Ordinal)&&
                detail.Length+subject.Length+2<=memoryCorrection.MaxLength)
                detail=subject+"  "+detail;
            memoryCorrection.Text=detail;
            memoryOriginal=memoryCorrection.Text;
        }
        MemoryChanged();memoryCorrection.Focus();memoryCorrection.BringIntoView();
    }
    void EndCorrection(){
        memoryOriginal=memoryEditing=null;memoryCorrection.Clear();
    }
    void ForgetMemory(MemoryCard entry){
        string prompt=entry==null?"清空全部 "+H.Mem.Cards.Count+" 条记忆？包括置顶及被筛选隐藏的条目。":
            "删除这条记忆？\n"+Scholar.Clip(entry.Title,80);
        if(MessageBox.Show(this,prompt+"\n此操作无法撤销，原始日程、笔记和科研归档会保留。","持久记忆",
            MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        bool ok=entry==null?H.Mem.Clear():H.Mem.Remove(entry.Id);
        if(ok)H.ResetMemoryContext();
        if(ok&&(entry==null||entry.Id==memoryEditing))EndCorrection();
        MemoryChanged();
    }
    void ListMemories(){
        if(Current!=8||memoryFilling||memoryRows==null)return;
        string kind=memoryKind.SelectedItem as string??"全部类别",q=memoryQuery.Text.Trim();
        var found=H.Mem.Cards.Where(c=>kind=="全部类别"||kind=="仅置顶"&&c.Pinned||
                kind=="待整理"&&c.Pending||c.Kind==kind)
            .Where(c=>q==""||new[]{c.Title,c.Kind,c.Text,c.Summary,c.Tags}.Any(v=>v!=null&&v.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0))
            .OrderByDescending(c=>c.Pinned).ThenByDescending(c=>c.Changed).ToList();
        memoryCount.Text="记忆库  "+found.Count;
        memoryRows.Children.Clear();
        if(found.Count==0){
            memoryRows.Children.Add(Gap(Card(T(H.Mem.Cards.Count==0?"还没有记忆。可以先在上方写一条常用偏好。":
                "没有符合条件的记忆，请更换类别或搜索词。",13,Muted),"White",14),10));return;
        }
        const int perPage=8;
        int last=(found.Count-1)/perPage;memoryPage=Math.Min(last,Math.Max(0,memoryPage));
        bool writable=!H.Mem.ReadOnly;
        foreach(var c in found.Skip(memoryPage*perPage).Take(perPage)){
            var pin=Btn(c.Pinned?"取消置顶":"置顶",()=>{H.Mem.Pin(c.Id);MemoryChanged();},2);
            var edit=Btn("更正",()=>BeginCorrection(c),5);
            var remove=Btn("删除",()=>ForgetMemory(c),3);
            pin.IsEnabled=remove.IsEnabled=writable;edit.IsEnabled=D.Remember&&writable;
            string date=c.Changed>0&&c.Changed<=DateTime.MaxValue.Ticks?new DateTime(c.Changed).ToString("yyyy-MM-dd HH:mm"):"";
            string meta=(c.Pinned?"置顶  ·  ":"")+c.Kind+"    "+date+(c.Pending?(c.Historical?"  ·  旧资料":"  ·  待整理"):(c.Summary!=""?"  ·  AI 已整理":""));
            var title=Stack(T(Scholar.Clip(c.Title,70),14,Ink,true),Gap(T(meta,12,Green),5));
            title.ToolTip=c.Title;
            var box=Stack(Pair(Gap(title,0,10),Row(pin,edit,remove)));
            bool summarized=!string.IsNullOrWhiteSpace(c.Summary)&&c.Summary!=c.Text;
            string text=(summarized?c.Summary:c.Text)??"";
            if(text!=""&&(text!=c.Title||text.Length>70))box.Children.Add(Gap(T(Scholar.Clip(text,240),14,Ink),9));
            if(!string.IsNullOrWhiteSpace(c.Tags))box.Children.Add(Gap(T(Scholar.Clip(c.Tags,140),12,Muted),7));
            if((summarized||text.Length>240)&&!string.IsNullOrWhiteSpace(c.Text))
                box.Children.Add(Gap(new Expander{Header="查看记忆摘录",FontSize=13,Foreground=B(Green),Content=Gap(T(c.Text,13,Muted),6)},8));
            memoryRows.Children.Add(Gap(Card(box,"White",14),10));
        }
        if(last==0)return;
        var prev=Btn("上一页",()=>{memoryPage--;ListMemories();memoryCount.BringIntoView();});
        var next=Btn("下一页",()=>{memoryPage++;ListMemories();memoryCount.BringIntoView();});
        prev.IsEnabled=memoryPage>0;next.IsEnabled=memoryPage<last;
        memoryRows.Children.Add(Gap(Pair(T("第 "+(memoryPage+1)+" / "+(last+1)+" 页",13,Muted),Row(prev,next))));
    }
}
}