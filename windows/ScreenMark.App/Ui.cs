namespace ScreenMark.App;
static class Ui {
 public static bool Chinese {get;set;}
 public static string T(string zh,string en)=>Chinese?zh:en;
 public static string Action(string key)=>key switch {"preferences"=>T("偏好设置","Preferences"),"toolbar"=>T("浮动工具条","Floating toolbar"),"sizeUp"=>T("调大效果","Increase effect size"),"sizeDown"=>T("调小效果","Decrease effect size"),"toggleControls"=>T("显示或隐藏绘制工具","Show or hide drawing tools"),"togglePassthrough"=>T("切换鼠标穿透","Toggle mouse passthrough"),"copy"=>T("复制","Copy"),"save"=>T("保存","Save"),"pin"=>T("贴图","Pin"),"hang"=>T("挂架","Hang"),"capture"=>T("区域截图","Capture region"),"fullScreen"=>T("全桌面截图","Capture desktop"),"recordRegion"=>T("区域录制","Record region"),"stopRecording"=>T("停止录制","Stop recording"),"clothesline"=>T("晾衣架","Clothesline"),"restorePin"=>T("恢复贴图","Restore pin"),"draw"=>T("桌面标注","Draw"),"whiteboard"=>T("白板","Whiteboard"),"highlight"=>T("鼠标高亮","Highlight"),"laser"=>T("激光笔","Laser"),"spotlight"=>T("聚光灯","Spotlight"),"magnifier"=>T("放大镜","Magnifier"),"guide"=>T("快捷键","Guide"),"keystrokes"=>T("按键显示","Keystrokes"),_=>key};
 public static string Hint(string key)=>Action(key)+(key switch {"sizeUp"=>" · Ctrl++","sizeDown"=>" · Ctrl+-","toggleControls"=>" · Ctrl+F10","togglePassthrough"=>" · Ctrl+F11",_=>""});
}
