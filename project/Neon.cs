using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace GDTimer
{
    public partial class MainWindow
    {
        private Canvas face, days;
        private TextBlock statusText, total, levelCount, countCaption, month, heading, levelsTitle, startup, periodLabel, shortcut;
        private TextBlock[] weekdays = new TextBlock[7];
        private StackPanel levels;
        private ScrollViewer scroll;
        private Button hotkeyButton, languageButton, periodButton;
        private Border toggle;
        private bool autorun;
        private DateTime today = DateTime.Today;
        private DateTime? selection;
        private DateTime Day { get { return selection ?? DateTime.Today; } }
        private static string L(string ru,string en) { return Lang.IsRu() ? ru : en; }

        private static T Place<T>(Canvas area,T item,double x,double y,double w,double h) where T:FrameworkElement
        {
            Canvas.SetLeft(item,x); Canvas.SetTop(item,y);
            item.Width=w; item.Height=h;
            area.Children.Add(item);
            return item;
        }

        private static DropShadowEffect Glow(string color,double blur,double opacity)
        {
            return new DropShadowEffect { Color=((SolidColorBrush)B(color)).Color, BlurRadius=blur,
                ShadowDepth=0, Opacity=opacity };
        }

        private static LinearGradientBrush Fade(string from,string to,double angle)
        {
            return new LinearGradientBrush(((SolidColorBrush)B(from)).Color,((SolidColorBrush)B(to)).Color,angle);
        }

        private TextBlock Label(double x,double y,double w,double h,double size,bool bold=false,bool center=false)
        {
            var text=new TextBlock { FontSize=size, Foreground=B(TextHex),
                FontWeight=bold ? FontWeights.Bold : FontWeights.Normal,
                TextAlignment=center ? TextAlignment.Center : TextAlignment.Left };
            Place(face,new Border { Child=new Viewbox { Child=text, StretchDirection=StretchDirection.DownOnly,
                HorizontalAlignment=center?HorizontalAlignment.Center:HorizontalAlignment.Left, VerticalAlignment=VerticalAlignment.Center } },x,y,w,h);
            return text;
        }

        private Button Hit(double x,double y,double w,double h,Action action)
        {
            var b=Place(face,new Button { Padding=new Thickness(0) },x,y,w,h);
            b.Click+=(s,e)=>action();
            return b;
        }

        // Retain the supplied frame, ornaments and icons. All variable regions
        // are cut out of the artwork in its original 750 x 1280 coordinate space.
        private void Artwork()
        {
            BitmapFrame art;
            using(var file=typeof(MainWindow).Assembly.GetManifestResourceStream("Neon.png"))
                art=BitmapFrame.Create(file,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            var holes=new GeometryGroup { FillRule=FillRule.Nonzero };
            Action<double,double,double,double> slot=(x,y,w,h)=>
                holes.Children.Add(new RectangleGeometry(new Rect(x,y,w,h),7,7));
            slot(102,40,87,34);
            slot(100,129,247,32);
            slot(64,163,391,74);
            slot(577,192,117,79);
            slot(124,345,389,50);
            slot(84,408,602,37);
            slot(63,460,634,250);
            slot(63,710,386,66);
            slot(106,829,394,39);
            slot(49,878,665,178);
            slot(102,1118,150,33);
            slot(141,1160,65,29);
            slot(319,1117,111,68);
            slot(432,1123,81,76);
            slot(583,1118,103,64);
            var outline=new RectangleGeometry(new Rect(18,9,719,1251),51,51);
            face.Clip=outline;
            face.Background=B("#030c20");
            Place(face,new Border { Background=Fade("#001424","#003235",0) },54,125,412,118);
            Place(face,new Border { Background=Fade("#080f32","#041020",55) },60,456,640,324);
            Place(face,new Border { Background=Fade("#02091c","#03091e",0) },48,877,667,178);
            var image=Place(face,new Image { Source=art, Stretch=Stretch.Fill,
                Clip=new CombinedGeometry(GeometryCombineMode.Exclude,outline,holes) },0,0,750,1280);
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            // Feather the panel edges into the surrounding light.
            Wash(51,157,411,83,Fade("#001126","#00232e",0),12);
            Wash(97,125,262,38,Fade("#021024","#002330",0),8);
            Wash(574,188,121,84,Fade("#021526","#020e1f",90),9);
            Wash(114,337,410,62,B("#030c1d"),12);
            Wash(78,403,616,43,B("#030b1d"),9);
            Wash(61,457,640,259,Fade("#070f32","#041020",55),8);
            Wash(61,700,400,79,Fade("#06102a","#041020",55),10);
            Wash(103,825,410,45,Fade("#050e27","#030d26",0),10);
            Wash(98,1114,155,39,B("#030c20"),8);
            Wash(315,1110,202,91,B("#020e20"),10);
            Wash(575,1111,116,79,B("#060c25"),9);
        }

        private void Wash(double x,double y,double w,double h,Brush paint,double blur)
        {
            Place(face,new Border { Background=paint, CornerRadius=new CornerRadius(10),
                Effect=new BlurEffect { Radius=blur }, IsHitTestVisible=false },x,y,w,h);
        }

        private UIElement BuildLayout()
        {
            face=new Canvas { Width=750, Height=1280 };
            Artwork();
            statusText=Label(106,39,85,35,20,false,true);
            statusText.Text=Lang.T("status_menu");
            statusText.MaxWidth=124;
            statusText.TextTrimming=TextTrimming.CharacterEllipsis;
            languageButton=Hit(45,31,158,54,ShowMenu);
            languageButton.ToolTipOpening+=(s,e)=>languageButton.ToolTip=statusText.ToolTip ?? statusText.Text;
            languageButton.ToolTip="GDTimer";
            Hit(578,25,74,55,Hide);
            Hit(653,25,70,55,Hide);
            heading=Label(106,128,228,32,20);
            total=Label(72,150,380,95,75,true);
            total.Foreground=B("#a5ffff");
            total.Effect=Glow("#00ffc6",15,.45);
            levelCount=Label(578,187,115,45,36,true,true);
            levelCount.Foreground=B(AccentHex);
            levelCount.Effect=Glow("#00ff64",10,.45);
            countCaption=Label(578,230,115,34,21,false,true);
            month=Label(134,345,345,48,32,true);
            Hit(65,345,435,50,()=>SelectDay(DateTime.Today));
            Hit(572,346,56,50,()=>Go(-1));
            Hit(642,346,56,50,()=>Go(1));
            for(int i=0;i<7;i++) {
                weekdays[i]=Label(77+i*89.2,408,75,36,22,false,true);
                weekdays[i].Foreground=B("#b4b8e4");
            }
            days=Place(face,new Canvas(),59,454,644,328);
            levelsTitle=Label(110,830,360,37,21);
            levels=new StackPanel();
            scroll=Place(face,new ScrollViewer { Content=levels, VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled, PanningMode=PanningMode.VerticalOnly },50,878,663,180);
            shortcut=Label(105,1118,140,33,18);
            hotkeyButton=Hit(121,1154,102,39,StartRecording);
            hotkeyButton.Foreground=B(MutedHex);
            hotkeyButton.FontSize=22;
            hotkeyButton.FontWeight=FontWeights.SemiBold;
            hotkeyButton.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                @"<ControlTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" TargetType=""Button"">
                <Border Background=""Transparent""><Viewbox StretchDirection=""DownOnly"" Margin=""6,1""><ContentPresenter/></Viewbox></Border></ControlTemplate>");
            startup=Label(324,1119,101,60,19);
            toggle=Place(face,new Border { CornerRadius=new CornerRadius(19), BorderThickness=new Thickness(2),
                Padding=new Thickness(4), Child=new Ellipse { Fill=Brushes.White, Width=24,Height=24 } },442,1131.5,61,35);
            SetSwitch(AutorunEnabled());
            Hit(264,1105,257,100,()=>{ SetAutorun(!autorun); SetSwitch(AutorunEnabled()); });
            periodLabel=Label(584,1119,102,60,20,false,true);
            periodButton=Hit(530,1105,186,100,ChoosePeriod);
            var frame=new Canvas { Width=720,Height=1252 };
            Place(frame,face,-18,-9,750,1280);
            return new Viewbox { Child=frame, Stretch=Stretch.Uniform };
        }

        private void HotkeyMessage(string message)
        {
            hotkeyButton.Content=message;
            hotkeyButton.ToolTip=message;
            bool hint=message==Lang.T("rec_hint") || message==Lang.T("rec_busy");
            shortcut.Text=hint ? message : Lang.T("hotkey_label");
            if(hint) hotkeyButton.Content=recording?"…":"!";
        }

        private void SetSwitch(bool on)
        {
            autorun=on;
            toggle.Background=B(on?"#00843f":"#182948");
            toggle.BorderBrush=B(on?"#39ff84":"#455a87");
            toggle.Child.SetValue(HorizontalAlignmentProperty,on?HorizontalAlignment.Right:HorizontalAlignment.Left);
            toggle.Effect=on?Glow("#00ff77",12,.5):null;
        }
        private ContextMenu Flyout(Button anchor, bool above)
        {
            var popup=new ContextMenu {
                Style=(Style)Resources["Flyout"], PlacementTarget=anchor,
                Placement=PlacementMode.Custom
            };
            popup.CustomPopupPlacementCallback=(size,target,offset)=>{
                double x=above ? target.Width-size.Width+7 : -7;
                var top=new CustomPopupPlacement(new Point(x,-size.Height),PopupPrimaryAxis.Horizontal);
                var bottom=new CustomPopupPlacement(new Point(x,target.Height),PopupPrimaryAxis.Horizontal);
                return above ? new[]{top,bottom} : new[]{bottom,top};
            };
            return popup;
        }

        private Separator MenuRule()
        {
            return new Separator { Template=(ControlTemplate)Resources["Rule"] };
        }

        private void ShowMenu()
        {
            var popup=Flyout(languageButton,false);
            foreach(var code in new[]{"ru","en"}) {
                var item=new MenuItem { Style=(Style)Resources["Choice"], Header=code=="ru"?"Русский":"English", IsChecked=Lang.Current==code };
                item.Click+=(s,e)=>SetLang(code);
                popup.Items.Add(item);
            }
            popup.Items.Add(MenuRule());
            var exit=new MenuItem { Style=(Style)Resources["Choice"], Header=Lang.T("quit") };
            exit.Click+=(s,e)=>{ if(QuitRequested!=null) QuitRequested(); };
            popup.Items.Add(exit);
            popup.IsOpen=true;
        }

        private enum Period { Day, Week, Month }
        private Period period;
        private DateTime first, last;
        private readonly System.Collections.Generic.Dictionary<string,long> byLevel =
            new System.Collections.Generic.Dictionary<string,long>();

        private string PeriodName(Period value)
        {
            if(value==Period.Week) return L("За неделю","Week");
            if(value==Period.Month) return L("За месяц","Month");
            return L("За день","Day");
        }

        private void ChoosePeriod()
        {
            var menu=Flyout(periodButton,true);
            foreach(Period option in Enum.GetValues(typeof(Period))) {
                var item=new MenuItem { Style=(Style)Resources["Choice"], Header=PeriodName(option), IsChecked=period==option };
                item.Click+=(s,e)=>{ period=option; SelectDay(Day); };
                menu.Items.Add(item);
            }
            menu.Items.Add(MenuRule());
            var reset=new MenuItem { Style=(Style)Resources["Choice"], Header=L("Сегодня","Today") };
            reset.Click+=(s,e)=>{ period=Period.Day; SelectDay(DateTime.Today); };
            menu.Items.Add(reset);
            menu.IsOpen=true;
        }

        private void SetRange()
        {
            first=last=Day;
            if(period==Period.Week) {
                first=Day.AddDays(-(((int)Day.DayOfWeek+6)%7));
                last=first.AddDays(6);
            } else if(period==Period.Month) {
                first=new DateTime(Day.Year,Day.Month,1);
                last=first.AddMonths(1).AddDays(-1);
            }
            periodLabel.Text=PeriodName(period);
            string title=period==Period.Week ? first.ToString("dd.MM")+" – "+last.ToString("dd.MM")
                : period==Period.Month ? Lang.MonthName(first.Month)+" "+first.Year : Lang.DayTitle(Day);
            bool now=period==Period.Day && !selection.HasValue;
            heading.Text=now?Lang.T("hero_today"):title.ToUpper();
            levelsTitle.Text=now?Lang.T("levels_today"):L("УРОВНИ · ","LEVELS · ")+title.ToUpper();
        }

        private void SelectDay(DateTime day)
        {
            selection=day==DateTime.Today?(DateTime?)null:day;
            viewMonth=new DateTime(day.Year,day.Month,1);
            scroll.ScrollToTop();
            RefreshAll();
        }

        public void ApplyLanguage()
        {
            shortcut.Text=Lang.T("hotkey_label");
            startup.Text=L("Запускать\nс Windows","Start with\nWindows");
            for(int i=0;i<7;i++) weekdays[i].Text=Lang.Weekday(i);
            if(recording) HotkeyMessage(Lang.T("rec_hint"));
            RefreshAll();
        }

        private string renderedTotal;
        private void UpdateSummary()
        {
            long seconds=0;
            for(var date=first;date<=last;date=date.AddDays(1)) seconds+=store.Get(date);
            string value=seconds==0?Lang.T("today_none"):FmtWords(seconds);
            if(renderedTotal!=value) {
                renderedTotal=value;
                total.Inlines.Clear();
                foreach(string part in value.Split(' ')) {
                    bool number=char.IsDigit(part[0]);
                    total.Inlines.Add(new System.Windows.Documents.Run((total.Inlines.Count==0?"":" ")+part)
                        {FontSize=number?75:59, Foreground=Fade(total.Inlines.Count==0?"#57ff56":total.Inlines.Count==1?"#4dff8d":"#82fffa",total.Inlines.Count<2?"#59ffb8":"#b3ffff",0)});
                }
            }
        }

        public void RefreshAll()
        {
            month.Text=Lang.MonthName(viewMonth.Month)+" "+viewMonth.Year;
            SetRange();
            UpdateSummary();
            RenderCalendar();
            UpdateLevels();
        }

        private void RenderCalendar()
        {
            days.Children.Clear();
            int offset=((int)viewMonth.DayOfWeek+6)%7;
            int count=DateTime.DaysInMonth(viewMonth.Year,viewMonth.Month);
            double pitch=offset+count>35?51.5:61.5;
            for(int i=0;i<count;i++) {
                DateTime date=viewMonth.AddDays(i);
                bool selected=date==Day;
                long seconds=store.Get(date);
                bool active=seconds>0;
                var cell=Place(days,new Border {
                    CornerRadius=new CornerRadius(24), Cursor=Cursors.Hand,
                    BorderThickness=new Thickness(selected?3:2),
                    BorderBrush=B(selected?"#caffaa":active?"#3eff79":"#0b1930"),
                    Background=active?new RadialGradientBrush(((SolidColorBrush)B("#00964a")).Color,
                        ((SolidColorBrush)B("#00dc54")).Color) { RadiusX=.48,RadiusY=.54 }:B("#07132b"),
                    Child=new TextBlock { Text=(i+1).ToString(), Foreground=B(active? "#efffff":"#b3bce2"),
                        FontSize=pitch>60?28:25, FontWeight=FontWeights.SemiBold, HorizontalAlignment=HorizontalAlignment.Center,
                        VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,-3,0,0) }
                },16+(offset+i)%7*89.2,15+(offset+i)/7*pitch,77,pitch-12);
                if(active || selected) cell.Effect=Glow(selected?"#6fff00":"#00ff55",selected ? 32 : 24, selected ? .98 : .55);
                if(selected) Place(days,new Ellipse { Fill=Brushes.White,IsHitTestVisible=false },
                    Canvas.GetLeft(cell)+35,Canvas.GetTop(cell)+cell.Height-10,6,6);
                cell.MouseEnter+=(s,e)=>cell.BorderBrush=Brushes.White;
                var stroke=cell.BorderBrush;
                cell.MouseLeave+=(s,e)=>cell.BorderBrush=stroke;
                cell.MouseLeftButtonDown+=(s,e)=>{ e.Handled=true; SelectDay(date); };
                SetDayTooltip(cell,date,seconds);
            }
        }

        private void UpdateLevels()
        {
            levels.Children.Clear();
            byLevel.Clear();
            for(var date=first;date<=last;date=date.AddDays(1)) {
                foreach(var pair in store.LevelsOn(date)) {
                    if(pair.Value<=0) continue;
                    long accumulated;
                    byLevel.TryGetValue(pair.Key,out accumulated);
                    byLevel[pair.Key]=accumulated+pair.Value;
                }
            }
            int n=byLevel.Count;
            levelCount.Text=n.ToString();
            string ru=n%100>=11 && n%100<=14 ? "уровней" : n%10==1 ? "уровень"
                : n%10>=2 && n%10<=4 ? "уровня" : "уровней";
            countCaption.Text=L(ru,n==1?"level":"levels");
            foreach(var entry in byLevel.OrderByDescending(p=>p.Value)) {
                bool active=first<=DateTime.Today && last>=DateTime.Today && entry.Key==currentLevel;
                var line=new Canvas { Width=660,Height=60 };
                Place(line,new TextBlock { Text=entry.Key, Foreground=B(TextHex),FontSize=25,
                    TextTrimming=TextTrimming.CharacterEllipsis },23,11,460,39);
                Place(line,new TextBlock { Text=FmtShort(entry.Value), Foreground=B(active?AccentHex:TextHex),
                    FontSize=25,FontWeight=FontWeights.Bold,TextAlignment=TextAlignment.Right },485,11,130,39);
                Place(line,new TextBlock { Text="›", FontSize=42,Foreground=B("#747eb2") },637,-2,20,58);
                Place(line,new Border { Background=B("#25335a") },13,59,637,1);
                var row=new Button { Content=line, Padding=new Thickness(0), Height=60 };
                string detail=entry.Key+"   "+FmtWords(entry.Value);
                row.ToolTip=detail;
                row.Click+=(s,e)=>{
                    var popup=Flyout(row,true);
                    popup.Items.Add(new MenuItem { Style=(Style)Resources["Choice"], Header=detail });
                    popup.IsOpen=true;
                };
                levels.Children.Add(row);
            }
        }
    }
}
