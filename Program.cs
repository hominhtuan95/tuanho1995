using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MusicApp;

internal static class Native {
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr param);
 public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr param);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hwnd, StringBuilder text, int max);
 [DllImport("user32.dll")] public static extern int GetWindowTextLengthW(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd, out RECT r);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern uint MapVirtualKeyW(uint code, uint mapType);
 [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);
 [StructLayout(LayoutKind.Sequential)] public struct RECT {public int Left,Top,Right,Bottom;}
 public static List<WinItem> Windows() { var result=new List<WinItem>(); EnumWindows((h,_)=>{if(!IsWindowVisible(h))return true; int n=GetWindowTextLengthW(h);if(n<1)return true;var sb=new StringBuilder(n+1);GetWindowTextW(h,sb,sb.Capacity);string name=sb.ToString().Trim();if(name.Length>0 && !name.Contains("Music",StringComparison.OrdinalIgnoreCase) && !name.Contains("dotnet.exe",StringComparison.OrdinalIgnoreCase) && !name.Contains("cmd.exe",StringComparison.OrdinalIgnoreCase))result.Add(new WinItem(name.Length>42?name[..42]:name,h));return true;},IntPtr.Zero);return result; }
 public static bool Size(IntPtr h,out int w,out int ht){w=ht=0;if(!IsWindow(h)||!GetClientRect(h,out var r))return false;w=r.Right-r.Left;ht=r.Bottom-r.Top;return w>=150&&ht>=150;}
 public static void Key(IntPtr h,int vk){if(!IsWindow(h))return;long scan=MapVirtualKeyW((uint)vk,0);PostMessageW(h,0x100,(IntPtr)vk,(IntPtr)(1L|(scan<<16)));PostMessageW(h,0x101,(IntPtr)vk,(IntPtr)(0xC0000001L|(scan<<16)));}
 public static async Task<bool> SendChat(IntPtr window, string message)
 {
  if (!IsWindow(window)) return false;
  Key(window, 0x0D);
  await Task.Delay(120);
  foreach (char character in message)
  {
   if (!PostMessageW(window, 0x0102, (IntPtr)character, (IntPtr)1))
    return false;
  }
  await Task.Delay(60);
  if (!IsWindow(window)) return false;
  Key(window, 0x0D);
  await Task.Delay(120);
  return IsWindow(window);
 }
 public static void AltD(IntPtr h){if(!IsWindow(h))return;long a=MapVirtualKeyW(0x12,0),d=MapVirtualKeyW(0x44,0);PostMessageW(h,0x104,(IntPtr)0x12,(IntPtr)(1L|(a<<16)));PostMessageW(h,0x104,(IntPtr)0x44,(IntPtr)(1L|(d<<16)|(1L<<29)));PostMessageW(h,0x105,(IntPtr)0x44,(IntPtr)(0xC0000001L|(d<<16)|(1L<<29)));PostMessageW(h,0x105,(IntPtr)0x12,(IntPtr)(0xC0000001L|(a<<16)));}
 public static bool Mouse(IntPtr h,uint msg,double x,double y,bool pressed=true){if(!Size(h,out int w,out int ht)||w<3||ht<3)return false;int px=Math.Clamp((int)(x*w),1,w-2),py=Math.Clamp((int)(y*ht),1,ht-2);return PostMessageW(h,msg,msg==0x202||!pressed?IntPtr.Zero:(IntPtr)1,(IntPtr)(((long)py<<16)|(uint)px));}
 public static void Click(IntPtr h,double x,double y){if(!Size(h,out int w,out int ht))return;int px=Math.Clamp((int)(x*w),1,w-2),py=Math.Clamp((int)(y*ht),1,ht-2);long lp=((long)py<<16)|(uint)px;PostMessageW(h,0x201,(IntPtr)1,(IntPtr)lp);PostMessageW(h,0x202,IntPtr.Zero,(IntPtr)lp);}
}
internal sealed record WinItem(string Name,IntPtr Handle) {public override string ToString()=> $"{Name} [HWND {Handle}]";}
internal sealed class SavedChar {public string Window {get;set;}="";public bool Chill {get;set;}=false;public int? ChillMode {get;set;}public bool Find {get;set;}=false;public bool Pickup {get;set;}=true;public bool[] Enabled {get;set;}=new bool[7];public string[] Intervals {get;set;}={"2","2","2","2","2","2","2"};}
internal sealed class SavedConfig {public SavedChar[] Characters {get;set;}=Enumerable.Range(0,4).Select(_=>new SavedChar()).ToArray();}
internal sealed class CharacterPanel:GroupBox {
 readonly MainForm app;readonly int idx; readonly ComboBox windows=new();readonly CheckBox[] chillModes=new CheckBox[9];
 readonly SemaphoreSlim gameInput = new(1, 1);
 readonly CheckBox find=new(),pickup=new();readonly CheckBox[] keys=new CheckBox[7];readonly TextBox[] times=new TextBox[7];readonly Button toggle=new();readonly Label status=new();CancellationTokenSource? cts;IntPtr active;
 public bool Running=>cts is {IsCancellationRequested:false};public IntPtr Active=>active;
 public IntPtr ChatTarget { get; private set; }
 public bool ControlsWindow(IntPtr window) => (cts != null && active == window) || ChatTarget == window;
 public CharacterPanel(MainForm parent,int index,SavedChar saved){app=parent;idx=index;Text="NHÂN VẬT "+index;Font=new Font("Segoe UI",10,FontStyle.Regular);BackColor=Color.White;ForeColor=Color.FromArgb(7,91,183);Padding=new Padding(5);Dock=DockStyle.Fill;
 var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=24,BackColor=Color.White,Padding=new Padding(2)};layout.AutoScroll=true;for(int r=0;r<24;r++)layout.RowStyles.Add(new RowStyle(SizeType.Absolute,r==0?36:r==1?36:32));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,68));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,32));Controls.Add(layout);
 toggle.Text="BẬT / TẮT AUTO";toggle.BackColor=Color.ForestGreen;toggle.FlatStyle=FlatStyle.Flat;toggle.Dock=DockStyle.Fill;toggle.ForeColor=Color.White;toggle.Click+=(_,_)=>Toggle();layout.Controls.Add(toggle,0,0);layout.SetColumnSpan(toggle,2);
 windows.DropDownStyle=ComboBoxStyle.DropDownList;windows.Dock=DockStyle.Fill;layout.Controls.Add(windows,0,1);layout.SetColumnSpan(windows,2);
 var chat = new TextBox
 {
  Dock = DockStyle.Fill,
  PlaceholderText = "Chát · nhập nội dung rồi nhấn Enter",
  AccessibleName = "Chát"
 };
 layout.Controls.Add(chat, 0, 2);
 layout.SetColumnSpan(chat, 2);
 bool sendingChat = false;
 chat.KeyDown += async (_, e) =>
 {
  if (e.KeyCode != Keys.Enter) return;
  e.SuppressKeyPress = true;
  string message = chat.Text.Trim();
  if (sendingChat || message.Length == 0) return;
  if (windows.SelectedItem is not WinItem target || !Native.IsWindow(target.Handle))
  {
   MessageBox.Show("Hãy chọn cửa sổ game để chát.");
   return;
  }

  if (app.Others(this).Any(panel => panel.ControlsWindow(target.Handle)))
  {
   MessageBox.Show("Cửa sổ game này đang được nhân vật khác điều khiển.");
   return;
  }
  sendingChat = true;
  ChatTarget = target.Handle;
  await gameInput.WaitAsync();
  try
  {
   if (await Native.SendChat(target.Handle, message))
   {
    if (chat.Text.Trim() == message) chat.Clear();
   }
   else
   {
    MessageBox.Show("Không gửi được nội dung đến cửa sổ game.");
   }
  }
  finally
  {
   gameInput.Release();
   sendingChat = false;
   ChatTarget = IntPtr.Zero;
  }
 };
 int savedMode = saved.ChillMode ?? (saved.Chill ? 3 : 0);
 for (int i = 0; i < chillModes.Length; i++)
 {
  var mode = new CheckBox
  {
   Text = i < 5 ? $"Gôm quái + {i + 3} Hoành Tảo"
                : $"Gôm quái + {i - 4} Lôi Động Cửu Thiên",
   Checked = savedMode == i + 1,
   ForeColor = Color.RoyalBlue,
   Dock = DockStyle.Fill
  };
  chillModes[i] = mode;
  layout.Controls.Add(mode, 0, i + (i < 5 ? 4 : 5));
  layout.SetColumnSpan(mode, 2);
 }
 foreach (var mode in chillModes)
 {
  mode.CheckedChanged += (_, _) =>
  {
   if (mode.Checked)
    foreach (var other in chillModes)
     if (other != mode) other.Checked = false;
  };
 }
 void AddModeSection(string title, int row, int first, int count)
 {
  var button = new Button { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
  layout.Controls.Add(button, 0, row);
  layout.SetColumnSpan(button, 2);
  bool expanded = false;
  void UpdateSection()
  {
   layout.SuspendLayout();
   button.Text = (expanded ? "▾ " : "▸ ") + title;
   for (int i = 0; i < count; i++)
   {
    chillModes[first + i].Visible = expanded;
    layout.RowStyles[row + 1 + i].Height = expanded ? 32 : 0;
   }
   layout.ResumeLayout(true);
  }
  button.Click += (_, _) =>
  {
   expanded = !expanded;
   UpdateSection();
  };
  UpdateSection();
 }
 AddModeSection("CVQ", 3, 0, 5);
 AddModeSection("Mao Sơn", 9, 5, 4);
 find.Text="Fam từng con";find.Checked=saved.Find;find.AutoSize=false;find.Dock=DockStyle.Fill;layout.Controls.Add(find,0,14);layout.SetColumnSpan(find,2);
 pickup.Text="Nhặt Đồ (Space)";pickup.Checked=saved.Pickup;pickup.AutoSize=true;
 layout.Controls.Add(new Label{Text="Tính năng",AutoSize=true},0,15);layout.Controls.Add(new Label{Text="Giây",AutoSize=true},1,15);
 string[] labels={"Skill 1","Skill 2","Skill 3","Skill 4","Skill 5","Bơm Máu (9)","Bơm Mana (0)"};
 for(int i=0;i<7;i++){keys[i]=new CheckBox{Text=labels[i],Checked=i<saved.Enabled.Length&&saved.Enabled[i],AutoSize=false,Dock=DockStyle.Fill,ForeColor=Color.Black};times[i]=new TextBox{Text=i<saved.Intervals.Length?saved.Intervals[i]:"2",Width=80,Anchor=AnchorStyles.Left};layout.Controls.Add(keys[i],0,i+16);layout.Controls.Add(times[i],1,i+16);}
 status.Text="Sẵn sàng";status.AutoSize=true;status.ForeColor=Color.SlateGray;layout.Controls.Add(status,0,23);layout.SetColumnSpan(status,2);
 windows.Tag=saved.Window;
 }
 public void RefreshWindows(List<WinItem> all){string previous=(windows.SelectedItem as WinItem)?.ToString()??(windows.Tag as string??"");windows.Items.Clear();foreach(var item in all)windows.Items.Add(item);int found=all.FindIndex(x=>x.ToString()==previous);windows.SelectedIndex=found>=0?found:-1;}
 int SelectedChillMode => Array.FindIndex(chillModes, mode => mode.Checked) + 1;
 public SavedChar Save()=>new(){Window=(windows.SelectedItem as WinItem)?.ToString()??"",ChillMode=SelectedChillMode,Find=find.Checked,Pickup=pickup.Checked,Enabled=keys.Select(k=>k.Checked).ToArray(),Intervals=times.Select(t=>t.Text).ToArray()};
 void Report(string msg){if(IsDisposed)return;try{if(IsHandleCreated)BeginInvoke((Action)(()=>{if(!IsDisposed)status.Text=msg;}));}catch(InvalidOperationException){}}
 public void Toggle(){if(cts != null){Stop();return;}if(windows.SelectedItem is not WinItem win||!Native.IsWindow(win.Handle)){MessageBox.Show($"Ô {idx}: chọn cửa sổ game hợp lệ.");return;}if(app.Others(this).Any(x=>x.ControlsWindow(win.Handle))){MessageBox.Show("Cửa sổ này đang được ô khác điều khiển.");return;}double[] intervals=new double[7];for(int i=0;i<7;i++){if(!double.TryParse(times[i].Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out intervals[i])||intervals[i]<0.1||intervals[i]>10800){MessageBox.Show($"Ô {idx}: thời gian tính năng {i+1} phải từ 0,1 đến 10800 giây.");return;}}
 bool[] flags=keys.Select(k=>k.Checked).ToArray();int chillMode=SelectedChillMode;bool finding=find.Checked,picking=true;active=win.Handle;cts=new CancellationTokenSource();var token=cts.Token;toggle.BackColor=Color.IndianRed;status.Text="Đang chạy";app.Save();_=Task.Run(async()=>{try{await Worker(win.Handle,flags,intervals,chillMode,finding,picking,token);}catch(OperationCanceledException){}catch(Exception ex){Report("Lỗi: "+ex.Message);}finally{try{if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)(()=>{toggle.BackColor=Color.ForestGreen;status.Text="Đã dừng";if(cts?.Token==token)cts=null;}));}catch(InvalidOperationException){}}});
 }
 public void Stop(){cts?.Cancel();toggle.BackColor=Color.ForestGreen;status.Text="Đã yêu cầu dừng";}
 static readonly Dictionary<char,(double x,double y)> Points=new(){{'A',(234d/864,213d/648)},{'B',(632d/864,217d/648)},{'C',(245d/864,453d/648)},{'D',(623d/864,446d/648)},{'E',(458d/864,549d/648)},{'F',(432d/864,97d/648)},{'G',(206d/864,343d/648)},{'H',(658d/864,341d/648)}};
 static readonly Dictionary<char, (double x, double y)> ParabolaPoints = new()
 {
  {'P', (234d / 864, 217d / 648)},
  {'Q', (300d / 864, 348d / 648)},
  {'R', (366d / 864, 427d / 648)},
  {'S', (432d / 864, 453d / 648)},
  {'T', (498d / 864, 427d / 648)},
  {'U', (564d / 864, 348d / 648)},
  {'V', (630d / 864, 217d / 648)}
 };
 const double MoveIntervalSeconds = 0.8;


 static string Route(int clicksPerRoute)
 {
  const int clicksPerPoint = 5;
  int shape = Random.Shared.Next(3);
  string points = shape switch
  {
   0 => "AFBHDECG",
   1 => "AFBCED",
   _ => "PQRSTUV"
  };
  int direction = Random.Shared.Next(2) == 0 ? 1 : -1;
  int start = shape == 0 ? Random.Shared.Next(points.Length) : (direction == 1 ? 0 : points.Length - 1);

  var clicks = new char[clicksPerRoute];
  for (int i = 0; i < clicks.Length; i++)
  {
   int step = (i / clicksPerPoint) % points.Length;
   int index = (start + direction * step + points.Length) % points.Length;
   clicks[i] = points[index];
  }

  int returnClicks = clicks.Length % clicksPerPoint;
  int returnStart = clicks.Length - returnClicks;
  if (returnClicks > 0 && returnStart >= 2 * clicksPerPoint)
  {
   char lastPoint = clicks[returnStart - 1];
   Array.Fill(clicks, char.ToLowerInvariant(lastPoint), returnStart, returnClicks);
  }

  return new string(clicks);
 }
 async Task Worker(IntPtr h,bool[] flags,double[] intervals,int chillMode,bool finding,bool picking,CancellationToken ct){
 bool moving = chillMode > 0;
 bool maoSon = chillMode >= 6;
 int returnIntervalSeconds = 195;
 int returnTravelSeconds = 18;
 int pressCount = maoSon ? chillMode - 5 : chillMode + 2;
 int firstF1Second = maoSon ? 4 : 1;
 int f1IntervalSeconds = maoSon ? 6 : 3;
 int fightSeconds = maoSon
     ? (pressCount == 1 ? 12 : 4 + 6 * pressCount)
     : pressCount * 3 - 1;
 const int clicksPerRoute = 38;
 var watch=System.Diagnostics.Stopwatch.StartNew();double Now()=>watch.Elapsed.TotalSeconds;var due=new double[7];double nextFind=0,nextPickup=0;string seq=moving?Route(clicksPerRoute):"";int pos=0,f1=0,center=0,esc=0;string phase="moving";double nextMove=0,fightEnd=0,nextF1=0,nextReturn=returnIntervalSeconds,returnEnd=0,nextCenter=0,nextEsc=0;
 while(!ct.IsCancellationRequested&&Native.IsWindow(h)){
 await gameInput.WaitAsync(ct);
 try
 {
 ct.ThrowIfCancellationRequested();
 double now=Now();if(moving&&now>=nextReturn&&!phase.StartsWith("return")){phase="return_pre_pause";returnEnd=now+2;Report("Tạm dừng mọi thao tác 2 giây");}
 if(phase=="return_pre_pause"){if(now<returnEnd){await Task.Delay(20,ct);continue;}Native.AltD(h);phase="return_clicks";center=0;nextCenter=now+.3;Report("Alt+D - nhấp trung tâm 10 lần");}
 if(phase=="return_clicks"){if(now>=nextCenter){if(!Native.Size(h,out _,out _)){nextCenter=now+.5;await Task.Delay(20,ct);continue;}Native.Click(h,.5,.5);center++;nextCenter=now+.25;if(center>=10){phase="return_wait";returnEnd=now+returnTravelSeconds;Report($"Đang chạy về trung tâm ({returnTravelSeconds} giây)");}}await Task.Delay(20,ct);continue;}
 if(phase=="return_wait"){if(now>=returnEnd){phase="return_escape";esc=0;nextEsc=now;Report("Đóng bản đồ: Esc 2 lần");}else{await Task.Delay(20,ct);continue;}}
 if(phase=="return_escape"){if(now>=nextEsc){Native.Key(h,0x1B);esc++;nextEsc=now+.25;if(esc>=2){phase="return_skill";returnEnd=now+3;f1=0;Report("Chờ và bấm F1 tại tâm");}}await Task.Delay(20,ct);continue;}
 if (phase == "return_skill")
 {
  if (now < returnEnd)
  {
   await Task.Delay(20, ct);
   continue;
  }
  Native.Key(h, 0x70);
  f1++;
  if (f1 < (maoSon ? 3 : 4))
  {
   returnEnd += maoSon ? 6 : 3;
   await Task.Delay(20, ct);
   continue;
  }
  phase = "return_pause";
 }
 if(phase=="return_pause"){if(now>=returnEnd){seq=Route(clicksPerRoute);pos=0;phase="moving";nextMove=now;nextReturn=now+returnIntervalSeconds;for(int i=0;i<7;i++)due[i]=now;nextFind=now;nextPickup=now;Report("Đang Chill");}else{await Task.Delay(20,ct);continue;}}
 if(finding&&now>=nextFind){Native.Key(h,0x09);nextFind=now+2.8;}
 if(picking&&now>=nextPickup){Native.Key(h,0x20);nextPickup=now+0.1;}
 int[] virtualKeys={0x31,0x32,0x33,0x34,0x35,0x39,0x30};
 for(int i=0;i<7;i++){if(!flags[i]||(moving&&i==0))continue;if(now>=due[i]){Native.Key(h,virtualKeys[i]);due[i]=now+intervals[i];}}
 if (moving && phase == "moving" && now >= nextMove)
 {
  if (pos == seq.Length)
  {
   phase = "fighting";
   fightEnd = now + fightSeconds;
   nextF1 = now + firstF1Second;
   f1 = 0;
  }
  else if (Native.Size(h, out int width, out int height) && width >= 3 && height >= 3)
  {
   char destination = seq[pos];
   char pointId = char.ToUpperInvariant(destination);
   var point = pointId >= 'P' ? ParabolaPoints[pointId] : Points[pointId];
   if (char.IsLower(destination))
    point = (1 - point.x, 1 - point.y);
   Native.Click(h, point.x, point.y);
   pos++;
   nextMove = now + MoveIntervalSeconds;
  }
  else
  {
   nextMove = now + .5;
  }
 }
 else if (moving && phase == "fighting")
 {
  if (now >= fightEnd)
  {
   seq = Route(clicksPerRoute);
   pos = 0;
   phase = "moving";
   nextMove = now;
  }
  else if (f1 < pressCount && now >= nextF1)
  {
   Native.Key(h, 0x70);
   f1++;
   nextF1 += f1IntervalSeconds;
  }
 }
 }
 finally
 {
  gameInput.Release();
 }
 await Task.Delay(50,ct);
 }
 }
}
internal sealed class MainForm:Form {
 readonly CharacterPanel[] chars = new CharacterPanel[4];
 readonly string config = System.IO.Path.Combine(
     Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "cam_ve_quan_4nv_net8.json");

 public MainForm()
 {
  Text = "Cẩm Vệ Quân · 4 nhân vật";
  AutoScaleMode = AutoScaleMode.Dpi;
  ClientSize = new Size(1050, 840);
  MinimumSize = new Size(780, 580);
  StartPosition = FormStartPosition.CenterScreen;
  var layout = new TableLayoutPanel
  {
   Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8)
  };
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
  layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
  Controls.Add(layout);

  var refresh = new Button { Text = "Làm mới cửa sổ game", Dock = DockStyle.Fill };
  refresh.Click += (_, _) => RefreshWindows();
  layout.Controls.Add(refresh, 0, 0);

  var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
  for (int i = 0; i < 2; i++)
  {
   grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
   grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
  }
  layout.Controls.Add(grid, 0, 1);

  SavedConfig saved;
  try
  {
   string source = System.IO.File.Exists(config) ? config : System.IO.Path.Combine(
       System.IO.Path.GetDirectoryName(config)!, "cam_ve_quan_net8.json");
   saved = JsonSerializer.Deserialize<SavedConfig>(System.IO.File.ReadAllText(source)) ?? new();
  }
  catch { saved = new(); }

  for (int i = 0; i < chars.Length; i++)
  {
   int number = i + 1;
   var panel = new CharacterPanel(this, number, i < saved.Characters.Length ? saved.Characters[i] : new SavedChar());
   chars[i] = panel;
   grid.Controls.Add(panel, i % 2, i / 2);
  }

  RefreshWindows();
  FormClosing += (_, _) =>
  {
   foreach (var panel in chars) panel.Stop();
   Save();
  };
 }
 public IEnumerable<CharacterPanel> Others(CharacterPanel current)=>chars.Where(c=>c!=current);
 void RefreshWindows(){var all=Native.Windows();foreach(var c in chars)c.RefreshWindows(all);}
 public void Save(){try{var saved=new SavedConfig{Characters=chars.Select(c=>c.Save()).ToArray()};System.IO.File.WriteAllText(config,JsonSerializer.Serialize(saved,new JsonSerializerOptions{WriteIndented=true}));}catch{}}
}
internal static class Program {
 [STAThread]
 static void Main()
 {
  const string instanceId = @"Local\CamVeQuan_87F65A3A_F0C9_4E5B_969B_13D7215FCE08";
  using var mutex = new Mutex(true, instanceId, out bool created);
  if (!created)
  {
   MessageBox.Show("Cẩm Vệ Quân đang chạy. Không thể mở thêm bản thứ hai!", "Cẩm Vệ Quân");
   return;
  }

  ApplicationConfiguration.Initialize();
  Application.Run(new MainForm());
 }
}
