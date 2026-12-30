using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Freeworker
{
    internal sealed partial class ZoneWindow
    {
        TextBlock caption;
        Border editBar;
        Grid slot;
        TextBox titleInput;
        bool editingTitle;
        Point? dragOrigin;

        // This editor stays in the visual tree across folder refreshes and relayouts.
        void InstallTitleBar()
        {
            slot=new Grid();
            DockPanel.SetDock(slot,Dock.Top);
            dock.Children.Add(slot);
            slot.Children.Add(header);
            header.MouseLeftButtonDown+=HeaderDown;
            header.MouseMove+=MoveHeader;
            header.MouseLeftButtonUp+=delegate{EndHeaderPress();};
            header.LostMouseCapture+=delegate{dragOrigin=null;};
            titleInput=new TextBox{
                TextAlignment=TextAlignment.Center,FontFamily=Ui.Font,FontSize=14,FontWeight=FontWeights.SemiBold,
                VerticalContentAlignment=VerticalAlignment.Center,MaxLength=60,
                Background=Brushes.Transparent,BorderThickness=new Thickness(0),
                Padding=new Thickness(5,0,4,0),Cursor=Cursors.IBeam,
                Foreground=Ui.B(Ui.Ink),CaretBrush=Ui.B(Ui.Accent),
                SelectionBrush=Ui.B("#9089FA"),SelectionOpacity=0.55,
                AcceptsReturn=false,AcceptsTab=false,TextWrapping=TextWrapping.NoWrap
            };
            System.Windows.Automation.AutomationProperties.SetName(titleInput,"分区名称");
            var confirm=Ui.Mini("\uE73E","保存名称（Enter）",()=>FinishTitleEdit(true));
            var cancel=Ui.Mini("\uE711","取消改名（Esc）",()=>FinishTitleEdit(false));
            confirm.Focusable=cancel.Focusable=false;
            confirm.Width=cancel.Width=confirm.Height=cancel.Height=24;
            editBar=Ui.Box(Ui.LineUp(null,Ui.Row(confirm,cancel),titleInput),"#FAFBFF",5).Margin(9,0,9,0);
            editBar.HorizontalAlignment=HorizontalAlignment.Center;
            editBar.VerticalAlignment=VerticalAlignment.Center;
            editBar.Height=26;editBar.MinWidth=158;editBar.MaxWidth=246;
            editBar.Visibility=Visibility.Collapsed;
            slot.Children.Add(editBar);
            titleInput.KeyDown+=delegate(object sender,KeyEventArgs e){
                // Let the input method handle its own candidate and composition keys.
                if(e.Key==Key.Enter || e.Key==Key.Escape || e.Key==Key.Tab){
                    e.Handled=true;FinishTitleEdit(e.Key!=Key.Escape);
                }
            };
            PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){
                if(editingTitle&&!editBar.IsMouseOver)FinishTitleEdit(true);
            };
            titleInput.LostKeyboardFocus+=delegate(object sender,KeyboardFocusChangedEventArgs e){
                if(editingTitle && e.NewFocus!=null && !editBar.IsKeyboardFocusWithin &&
                   !(e.NewFocus is MenuItem))FinishTitleEdit(true);
            };
            Deactivated+=delegate{FinishTitleEdit(true);};
            IsVisibleChanged+=delegate{if(!IsVisible)FinishTitleEdit(true);};
        }
        void HeaderDown(object sender,MouseButtonEventArgs e)
        {
            if(!Ui.HeaderHit(e.OriginalSource)||editingTitle)return;
            if(e.ClickCount==1&&Keyboard.Modifiers==ModifierKeys.None)host.ClearChoices();
            if(e.ClickCount==2)
            {
                e.Handled=true;
                EndHeaderPress();
                if(e.OriginalSource==caption)BeginTitleEdit();else host.Fold(zone);
                return;
            }
            if(host.Data.Locked||e.LeftButton!=MouseButtonState.Pressed)return;
            if(header.CaptureMouse())dragOrigin=e.GetPosition(header);
        }
        void EndHeaderPress()
        {
            dragOrigin=null;
            if(header.IsMouseCaptured)header.ReleaseMouseCapture();
        }
        void MoveHeader(object sender,MouseEventArgs e)
        {
            if(!dragOrigin.HasValue)return;
            if(host.Data.Locked || editingTitle || e.LeftButton!=MouseButtonState.Pressed)
            {EndHeaderPress();return;}
            var d=e.GetPosition(header)-dragOrigin.Value;
            if(Math.Abs(d.X)<SystemParameters.MinimumHorizontalDragDistance &&
               Math.Abs(d.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            EndHeaderPress();
            if(revealing)ApplyPosition();
            host.Remember();Changing=true;
            try{DragMove();}
            catch(InvalidOperationException err){Diag.Write("InlineTitle",err);}
            finally{Changing=false;FinishMove();}
        }
        void UpdateCaption()
        {
            Title="freeworker · "+zone.Title;
            caption.Text=zone.Title;
            caption.ToolTip=zone.Title+"   ·   "+host.Kind(zone)+"\n双击名称重命名，双击空白处收放";
        }
        internal void BeginTitleEdit()
        {
            if(editingTitle || !IsVisible)return;
            editingTitle=true;
            header.Visibility=Visibility.Hidden;
            editBar.Visibility=Visibility.Visible;
            Glass.Editing(true);
            titleInput.Text=zone.Title;
            editBar.UpdateLayout();
            titleInput.Focus();
            titleInput.SelectAll();
        }
        internal void FinishTitleEdit(bool save)
        {
            if(!editingTitle)return;
            editingTitle=false;
            var value=titleInput.Text.Replace('\n',' ').Replace('\r',' ').Trim();
            editBar.Visibility=Visibility.Collapsed;
            header.Visibility=Visibility.Visible;
            Glass.Editing(false);
            if(!save || value.Length==0 || value==zone.Title)return;
            host.Remember();zone.Title=value;
            UpdateCaption();
            host.TitleChanged();
        }
    }
}
