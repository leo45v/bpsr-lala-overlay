using System.Windows;
using System.Windows.Markup;

namespace LalaOverlay;

/// <summary>The dark look of the window: switches instead of check boxes, thin sliders and scroll bars, dark lists.</summary>
public static class Styles
{
    public const string Card = "#18191C", Line = "#26282D", Ink = "#E8ECF3", Soft = "#9A9EA6";

    /// <summary>The accent colors offered as circles; the last one lets you pick any color.</summary>
    public static readonly string[] Colors = { "#4A9BE8", "#2CC9E0", "#3CCB94", "#F2C230", "#F29A45", "#EE6B6B", "#EE7DBA", "#A98AF0" };
    public static string Chosen = "#3CCB94";
    public static string Accent => Chosen;
    public static string AccentDark => Mix(Chosen, "#111214", .82);
    public static string AccentOver => Mix(Chosen, "#FFFFFF", .25);
    static string Switch => Mix(Chosen, "#111214", .45);
    /// <summary>Dark text or light text, whichever reads better on the accent.</summary>
    public static string OnAccent { get { var c = Parse(Chosen); return c.R * .3 + c.G * .59 + c.B * .11 > 150 ? "#0B1210" : "#FFFFFF"; } }
    public static System.Windows.Media.Color Parse(string h) => (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(h);
    public static string Mix(string a, string b, double t)
    {
        var x = Parse(a); var y = Parse(b);
        byte M(byte p, byte q) => (byte)Math.Round(p + (q - p) * t);
        return $"#{M(x.R, y.R):X2}{M(x.G, y.G):X2}{M(x.B, y.B):X2}";
    }
    public static string FromHue(double h)
    {
        double s = .62, v = .92, c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        var (r, g, b) = h < 60 ? (c, x, 0d) : h < 120 ? (x, c, 0d) : h < 180 ? (0d, c, x) : h < 240 ? (0d, x, c) : h < 300 ? (x, 0d, c) : (c, 0d, x);
        return $"#{(int)((r + m) * 255):X2}{(int)((g + m) * 255):X2}{(int)((b + m) * 255):X2}";
    }
    static ResourceDictionary applied;

    const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#E8ECF3'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition/></Grid.ColumnDefinitions>
            <Border x:Name='Track' Width='34' Height='18' CornerRadius='9' Background='#34363C' VerticalAlignment='Top' Margin='0,2,0,0'>
              <Ellipse x:Name='Dot' Width='12' Height='12' Fill='#B4B7BD' HorizontalAlignment='Left' Margin='3,0,0,0'/>
            </Border>
            <ContentPresenter Grid.Column='1' Margin='10,0,0,0' VerticalAlignment='Center'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Track' Property='Background' Value='{SWITCH}'/>
              <Setter TargetName='Dot' Property='HorizontalAlignment' Value='Right'/>
              <Setter TargetName='Dot' Property='Margin' Value='0,0,3,0'/>
              <Setter TargetName='Dot' Property='Fill' Value='#E8ECF3'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Track' Property='Opacity' Value='.85'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='SliderFill' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='#6A6E77'/></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='SliderEmpty' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='Slider'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Slider'>
          <Grid Height='20' Background='Transparent'>
            <Border Height='4' CornerRadius='2' Background='#2A2C31' VerticalAlignment='Center'/>
            <Track x:Name='PART_Track'>
              <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Style='{StaticResource SliderFill}'/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Style='{StaticResource SliderEmpty}'/></Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Width='14' Height='14' Fill='#E8ECF3' Stroke='#111214' StrokeThickness='2'/></ControlTemplate></Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='12'/>
    <Setter Property='MinWidth' Value='12'/>
    <Setter Property='Margin' Value='1,2,0,2'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb MinHeight='36'><Thumb.Template><ControlTemplate TargetType='Thumb'>
                <Grid Background='Transparent'><Border x:Name='T' Width='7' HorizontalAlignment='Right' CornerRadius='3.5' Background='#FFFFFF' Opacity='.22'/></Grid>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='T' Property='Opacity' Value='.42'/><Setter TargetName='T' Property='Width' Value='10'/></Trigger>
                  <Trigger Property='IsDragging' Value='True'><Setter TargetName='T' Property='Opacity' Value='.55'/><Setter TargetName='T' Property='Width' Value='10'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Thumb.Template></Thumb>
            </Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/><Setter Property='MinWidth' Value='0'/><Setter Property='Height' Value='12'/><Setter Property='Margin' Value='2,1,2,0'/>
        <Setter Property='Template'>
          <Setter.Value>
            <ControlTemplate TargetType='ScrollBar'>
              <Track x:Name='PART_Track'>
                <Track.Thumb><Thumb MinWidth='36'><Thumb.Template><ControlTemplate TargetType='Thumb'><Grid Background='Transparent'><Border Height='7' VerticalAlignment='Bottom' CornerRadius='3.5' Background='#FFFFFF' Opacity='.25'/></Grid></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
              </Track>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='#E8ECF3'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border x:Name='B' Padding='10,7' Background='Transparent' CornerRadius='4'><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='B' Property='Background' Value='#26282D'/></Trigger>
            <Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='{ACCENT}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='#E8ECF3'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border x:Name='Box' Background='#1C1D21' BorderBrush='#2A2C31' BorderThickness='1' CornerRadius='6'>
                    <TextBlock Text='&#xE70D;' FontFamily='Segoe MDL2 Assets' FontSize='10' Foreground='#9A9EA6' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,12,0'/>
                  </Border>
                  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='{ACCENT}'/></Trigger></ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='12,7,32,7' VerticalAlignment='Center'/>
            <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
              <Border Background='#1C1D21' BorderBrush='#2A2C31' BorderThickness='1' CornerRadius='6' Padding='4' Margin='0,4,0,0' MaxHeight='320' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'>
                <ScrollViewer><ItemsPresenter/></ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";

    public static void Apply(Application a)
    {
        if (applied != null) a.Resources.MergedDictionaries.Remove(applied);
        applied = (ResourceDictionary)XamlReader.Parse(Xaml.Replace("{ACCENT}", Accent).Replace("{SWITCH}", Switch));
        a.Resources.MergedDictionaries.Add(applied);
    }
}
