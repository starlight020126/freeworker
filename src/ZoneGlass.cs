using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Freeworker
{
    // Only the color layer and optional foreground fade. No desktop capture or wallpaper polling.
    internal sealed class ZoneGlass:Grid
    {
        internal const double Radius=4;
        readonly Border shade;
        readonly Grid contents;
        Layout settings;
        bool drag,editing,lastFade;int lastIdle,lastHover;
        int color=-1;
        public ZoneGlass(Grid foreground)
        {
            contents=foreground;
            // A zero-alpha layered window is click-through on Windows. Keep a one-step
            // alpha hit surface even when the visible background and icons fade completely.
            Children.Add(Ui.Box(null,"#01000000",Radius));
            shade=Ui.Box(null,"Transparent",Radius);
            shade.BorderThickness=new Thickness(1);shade.BorderBrush=Ui.B("#40FFFFFF");
            shade.IsHitTestVisible=false;
            Children.Add(shade);
            contents.Effect=new DropShadowEffect{ Color=Color.FromRgb(13,18,38),BlurRadius=4,ShadowDepth=1,Opacity=0.65,Direction=270 };
            Children.Add(contents);
            MouseEnter+=delegate{Transition(true,true);};
            MouseLeave+=delegate{Transition(drag,true);};
            IsVisibleChanged+=delegate{if(IsVisible)Transition(IsMouseOver||drag,false);};
        }
        public void Apply(Layout layout,int index)
        {
            color=index;shade.Background=Ui.B(String.IsNullOrEmpty(layout.TintColor)?Ui.Shades[color]:layout.TintColor);
            ((Border)Children[0]).CornerRadius=shade.CornerRadius=new CornerRadius(layout.Roundness);
            bool initial=settings==null;
            settings=layout;
            if(!initial&&IsVisible&&shade.HasAnimatedProperties&&lastIdle==layout.Opacity&&lastHover==layout.HoverOpacity&&lastFade==layout.FadeContents)return;
            lastIdle=layout.Opacity;lastHover=layout.HoverOpacity;lastFade=layout.FadeContents;
            Transition(IsMouseOver||drag,false);
        }
        public void Dragging(bool value)
        {
            if(drag==value)return;
            drag=value;Transition(IsMouseOver||drag,true);
        }
        public void Editing(bool value)
        {
            editing=value;Transition(IsMouseOver||drag,true);
        }
        public void Transition(bool active,bool animate)
        {
            if(settings==null)return;
            active=active||editing;
            double alpha=(active?settings.HoverOpacity:settings.Opacity)/100.0;
            double icons=active || !settings.FadeContents ? 1.0 : alpha;
            int duration=animate&&SystemParameters.ClientAreaAnimation ? (active?settings.FadeMs:settings.FadeMs*6/5) : 0;
            Fade(shade,alpha,duration);Fade(contents,icons,duration);
        }
        static void Fade(UIElement layer,double target,int duration)
        {
            double from=layer.Opacity;
            layer.BeginAnimation(OpacityProperty,null);
            layer.Opacity=target;
            if(duration==0 || Math.Abs(from-target)<0.001)return;
            var animation=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(duration)){
                FillBehavior=FillBehavior.Stop,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
            layer.BeginAnimation(OpacityProperty,animation);
        }
        internal double BackgroundAlpha{get{return shade.Opacity;}}
        internal double ContentAlpha{get{return contents.Opacity;}}
    }
}
