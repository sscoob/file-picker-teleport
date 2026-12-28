namespace FilePickerTeleport
{
    internal static class Theme
    {
        private const string Ns =
            " xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'" +
            " xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'" +
            " xmlns:local='clr-namespace:FilePickerTeleport;assembly=FilePickerTeleport'";

        // Black, white, one accent (#FF5C1A).
        private const string Resources = @"
  <SolidColorBrush x:Key='Accent' Color='#FF5C1A'/>
  <SolidColorBrush x:Key='Soft' Color='#9A9A9A'/>
  <SolidColorBrush x:Key='Muted' Color='#727272'/>
  <SolidColorBrush x:Key='{x:Static SystemColors.ControlBrushKey}' Color='#0B0B0B'/>
  <Style TargetType='TextBlock'>
    <Setter Property='Foreground' Value='#F5F5F5'/>
    <Setter Property='FontFamily' Value='Segoe UI'/>
    <Setter Property='FontSize' Value='14'/>
  </Style>
  <Style TargetType='ToolTip'>
    <Setter Property='HasDropShadow' Value='True'/>
    <Setter Property='MaxWidth' Value='440'/>
    <Setter Property='Foreground' Value='#F0F0F0'/>
    <Setter Property='FontFamily' Value='Segoe UI'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'>
      <Border Background='#161616' BorderBrush='#383838' BorderThickness='1' CornerRadius='6' Padding='9,5'>
        <ContentPresenter/>
      </Border>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='#F5F5F5'/>
    <Setter Property='FontFamily' Value='Segoe UI'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='B' Background='#1B1B1B' BorderBrush='#343434' BorderThickness='1' CornerRadius='8' Padding='13,7'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#262626'/><Setter TargetName='B' Property='BorderBrush' Value='#4A4A4A'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Background' Value='#141414'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#FF5C1A'/></Trigger>
        <Trigger Property='Tag' Value='Recording'><Setter TargetName='B' Property='Background' Value='#231209'/><Setter TargetName='B' Property='BorderBrush' Value='#FF5C1A'/><Setter Property='Foreground' Value='#FF9C70'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.38'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='GhostButton' TargetType='Button'>
    <Setter Property='Foreground' Value='#9A9A9A'/>
    <Setter Property='FontFamily' Value='Segoe UI'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='B' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='7' Padding='10,7'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#1D1D1D'/><Setter Property='Foreground' Value='White'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#FF5C1A'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.38'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='IconAction' TargetType='Button'>
    <Setter Property='Width' Value='26'/>
    <Setter Property='Height' Value='26'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Foreground' Value='#9A9A9A'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='B' Background='#222222' BorderBrush='#323232' BorderThickness='1' CornerRadius='6'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#2F2F2F'/><Setter TargetName='B' Property='BorderBrush' Value='#FF5C1A'/><Setter Property='Foreground' Value='White'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Background' Value='#181818'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='PagerButton' TargetType='Button'>
    <Setter Property='Width' Value='22'/>
    <Setter Property='Height' Value='22'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Foreground' Value='#B0B0B0'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='B' Background='#171717' BorderBrush='#2B2B2B' BorderThickness='1' CornerRadius='5'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#262626'/><Setter Property='Foreground' Value='White'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.3'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='CategoryChip' TargetType='Button'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='FontFamily' Value='Segoe UI'/>
    <Setter Property='FontSize' Value='11.5'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='Foreground' Value='#8E8E8E'/>
    <Setter Property='Margin' Value='0,0,6,0'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='B' Background='#141414' BorderBrush='#252525' BorderThickness='1' CornerRadius='6' Padding='9,3'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#1E1E1E'/><Setter TargetName='B' Property='BorderBrush' Value='#383838'/><Setter Property='Foreground' Value='#E0E0E0'/></Trigger>
        <Trigger Property='Tag' Value='Active'>
          <Setter TargetName='B' Property='Background' Value='#26130A'/>
          <Setter TargetName='B' Property='BorderBrush' Value='#FF5C1A'/>
          <Setter Property='Foreground' Value='White'/>
        </Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Keycap' TargetType='Border'>
    <Setter Property='Background' Value='#181818'/>
    <Setter Property='BorderBrush' Value='#2E2E2E'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='CornerRadius' Value='4'/>
    <Setter Property='Padding' Value='5,1'/>
    <Setter Property='VerticalAlignment' Value='Center'/>
  </Style>
  <Style TargetType='ListBoxItem'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
      <Border x:Name='B' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='9' Padding='6,7,10,7' Margin='0,1'>
        <DockPanel>
          <Border x:Name='Bar' DockPanel.Dock='Left' Width='3' Height='26' CornerRadius='1.5' Background='Transparent' VerticalAlignment='Center' Margin='0,0,7,0'/>
          <ContentPresenter/>
        </DockPanel>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#141414'/></Trigger>
        <Trigger Property='IsSelected' Value='True'>
          <Setter TargetName='B' Property='Background'>
            <Setter.Value>
              <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                <GradientStop Color='#202020' Offset='0'/>
                <GradientStop Color='#171717' Offset='1'/>
              </LinearGradientBrush>
            </Setter.Value>
          </Setter>
          <Setter TargetName='B' Property='BorderBrush' Value='#333333'/>
          <Setter TargetName='Bar' Property='Background' Value='#FF5C1A'/>
        </Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ListBox'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='Foreground' Value='White'/>
    <Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/>
  </Style>
  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='White'/>
    <Setter Property='FontFamily' Value='Segoe UI'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
      <Border x:Name='Track' Width='42' Height='24' Background='#252525' BorderBrush='#383838' BorderThickness='1' CornerRadius='12' Padding='2'>
        <Border x:Name='Knob' Width='18' Height='18' Background='#D4D4D4' CornerRadius='9' HorizontalAlignment='Left'/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='#585858'/></Trigger>
        <Trigger Property='IsChecked' Value='True'>
          <Setter TargetName='Track' Property='Background' Value='#FF5C1A'/>
          <Setter TargetName='Track' Property='BorderBrush' Value='#FF5C1A'/>
          <Setter TargetName='Knob' Property='Background' Value='White'/>
          <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/>
        </Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='White'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Track' Property='Opacity' Value='0.4'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Width' Value='9'/><Setter Property='MinWidth' Value='9'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
      <Grid Background='{TemplateBinding Background}'>
        <Track x:Name='PART_Track' IsDirectionReversed='True' Margin='2'>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
            <Border x:Name='T' Background='#343434' CornerRadius='3'/>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='T' Property='Background' Value='#545454'/></Trigger>
              <Trigger Property='IsDragging' Value='True'><Setter TargetName='T' Property='Background' Value='#FF5C1A'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </Grid>
    </ControlTemplate></Setter.Value></Setter>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/><Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='9'/><Setter Property='MinHeight' Value='9'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
          <Grid Background='{TemplateBinding Background}'>
            <Track x:Name='PART_Track' IsDirectionReversed='False' Margin='2'>
              <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
                <Border x:Name='T' Background='#343434' CornerRadius='3'/>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='T' Property='Background' Value='#545454'/></Trigger>
                  <Trigger Property='IsDragging' Value='True'><Setter TargetName='T' Property='Background' Value='#FF5C1A'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate></Setter.Value></Setter>
      </Trigger>
    </Style.Triggers>
  </Style>";

        public const string Popup = "<Border" + Ns + @" x:Name='Card' Margin='16' Background='#0B0B0B' BorderThickness='1' CornerRadius='14' RenderTransformOrigin='0.5,0.45'>
<Border.BorderBrush>
  <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
    <GradientStop Color='#3F3F3F' Offset='0'/>
    <GradientStop Color='#262626' Offset='0.35'/>
    <GradientStop Color='#1E1E1E' Offset='1'/>
  </LinearGradientBrush>
</Border.BorderBrush>
<Border.RenderTransform>
  <TransformGroup>
    <ScaleTransform x:Name='CardScale' ScaleX='1' ScaleY='1'/>
    <TranslateTransform x:Name='CardSlide' Y='0'/>
  </TransformGroup>
</Border.RenderTransform>
<Border.Effect><DropShadowEffect BlurRadius='26' ShadowDepth='8' Direction='270' Opacity='0.72' Color='#000000' RenderingBias='Performance'/></Border.Effect>
<Border.Resources>" + Resources + @"</Border.Resources>
<DockPanel>
  <Border DockPanel.Dock='Top' BorderBrush='#1C1C1C' BorderThickness='0,0,0,1' Padding='16,13,14,12'>
    <DockPanel>
      <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'>
        <StackPanel x:Name='Pager' Orientation='Horizontal' Visibility='Collapsed' VerticalAlignment='Center'>
          <Button x:Name='PrevPage' Style='{StaticResource PagerButton}' ToolTip='Previous 5 (Left / PageUp)'>
            <Path Data='M 4,0 L 0,4 L 4,8' Stroke='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Button}}' StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>
          </Button>
          <TextBlock x:Name='PageText' FontSize='11' Foreground='#8E8E8E' VerticalAlignment='Center' Margin='7,0'/>
          <Button x:Name='NextPage' Style='{StaticResource PagerButton}' ToolTip='Next 5 (Right / PageDown)'>
            <Path Data='M 0,0 L 4,4 L 0,8' Stroke='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Button}}' StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>
          </Button>
        </StackPanel>
        <Border x:Name='ModeBadge' Background='#141414' BorderBrush='#272727' BorderThickness='1' CornerRadius='6' Padding='8,3' Margin='8,0,0,0' VerticalAlignment='Center'>
          <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
            <Border x:Name='ModeDot' Width='6' Height='6' CornerRadius='3' Background='#FF5C1A' VerticalAlignment='Center' Margin='0,0,6,0'/>
            <TextBlock x:Name='ModeText' FontSize='11' Foreground='#9E9E9E'/>
          </StackPanel>
        </Border>
      </StackPanel>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
        <Border Width='22' Height='22' CornerRadius='6' Background='#1D1009' BorderBrush='#422010' BorderThickness='1' Margin='0,0,9,0' VerticalAlignment='Center'>
          <Path Data='M 1,1 L 5,4.5 L 1,8 M 5.5,1 L 9.5,4.5 L 5.5,8' Stroke='#FF5C1A' StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <TextBlock x:Name='Title' FontSize='15' FontWeight='SemiBold' Foreground='#F8F8F8' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
      </StackPanel>
    </DockPanel>
  </Border>
  <Border DockPanel.Dock='Top' Background='#0D0D0D' BorderBrush='#191919' BorderThickness='0,0,0,1' Padding='16,7,14,7'>
    <DockPanel>
      <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'>
        <Border x:Name='BatchBadge' Background='#231209' BorderBrush='#FF5C1A' BorderThickness='1' CornerRadius='6' Padding='8,2,5,2' Visibility='Collapsed' VerticalAlignment='Center'>
          <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
            <Button x:Name='BatchGo' Focusable='False' Cursor='Hand' VerticalAlignment='Center' ToolTip='Teleport or copy selected files (Enter)'>
              <Button.Template><ControlTemplate TargetType='Button'>
                <TextBlock x:Name='BT' Text='{TemplateBinding Content}' FontSize='11.5' FontWeight='SemiBold' Foreground='#FF5C1A'/>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='BT' Property='Foreground' Value='White'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Button.Template>
            </Button>
            <Button x:Name='ClearBatch' Focusable='False' Cursor='Hand' Margin='6,0,0,0' VerticalAlignment='Center' ToolTip='Clear selection (Esc)'>
              <Button.Template><ControlTemplate TargetType='Button'>
                <Border x:Name='CB' Background='Transparent' CornerRadius='3' Padding='3,0'>
                  <TextBlock x:Name='CT' Text='&#x2715;' FontSize='10' Foreground='#B0B0B0'/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='CB' Property='Background' Value='#3A1C0E'/><Setter TargetName='CT' Property='Foreground' Value='White'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Button.Template>
            </Button>
          </StackPanel>
        </Border>
        <Border x:Name='FilterBadge' Background='#231209' BorderBrush='#FF5C1A' BorderThickness='1' CornerRadius='6' Padding='8,2.5,5,2.5' Margin='6,0,0,0' Visibility='Collapsed' VerticalAlignment='Center'>
          <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
            <Path Data='M 4,0 A 4,4 0 1 0 4,8 A 4,4 0 1 0 4,0 M 7,7 L 9.8,9.8' Stroke='#FF5C1A' StrokeThickness='1.35' StrokeEndLineCap='Round' VerticalAlignment='Center' Margin='0,0,6,0'/>
            <TextBlock x:Name='FilterText' FontSize='11.5' FontWeight='Medium' Foreground='White' VerticalAlignment='Center' MaxWidth='132' TextTrimming='CharacterEllipsis'/>
            <Border Width='1.5' Height='11' CornerRadius='0.75' Background='#FF5C1A' Margin='2.5,0,0,0' VerticalAlignment='Center'/>
            <Button x:Name='ClearFilter' Focusable='False' Cursor='Hand' Margin='5,0,0,0' VerticalAlignment='Center' ToolTip='Clear filter (Esc)'>
              <Button.Template><ControlTemplate TargetType='Button'>
                <Border x:Name='CB' Background='Transparent' CornerRadius='3' Padding='3,0'>
                  <TextBlock x:Name='CT' Text='&#x2715;' FontSize='10' Foreground='#B0B0B0'/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='CB' Property='Background' Value='#3A1C0E'/><Setter TargetName='CT' Property='Foreground' Value='White'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Button.Template>
            </Button>
          </StackPanel>
        </Border>
        <Border x:Name='SearchHint' Background='#131313' BorderBrush='#222222' BorderThickness='1' CornerRadius='6' Padding='8,3' VerticalAlignment='Center' ToolTip='Just start typing anywhere to fuzzy-filter files or folders'>
          <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
            <Path Data='M 3.8,0 A 3.8,3.8 0 1 0 3.8,7.6 A 3.8,3.8 0 1 0 3.8,0 M 6.6,6.6 L 9.2,9.2' Stroke='#5A5A5A' StrokeThickness='1.3' StrokeEndLineCap='Round' VerticalAlignment='Center' Margin='0,0,6,0'/>
            <TextBlock Text='Type to filter' FontSize='11' Foreground='#666666' VerticalAlignment='Center'/>
          </StackPanel>
        </Border>
      </StackPanel>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
        <Button x:Name='CatAll' Style='{StaticResource CategoryChip}' Tag='Active' ToolTip='All files (Ctrl+1)'>All</Button>
        <Button x:Name='CatImages' Style='{StaticResource CategoryChip}' ToolTip='Images (Ctrl+2)'>Images</Button>
        <Button x:Name='CatVideos' Style='{StaticResource CategoryChip}' ToolTip='Videos (Ctrl+3)'>Videos</Button>
        <Button x:Name='CatDocs' Style='{StaticResource CategoryChip}' ToolTip='Documents (Ctrl+4)'>Docs</Button>
        <Button x:Name='CatDialog' Style='{StaticResource CategoryChip}' Visibility='Collapsed' ToolTip='Matching this dialog (Ctrl+5)'>Match</Button>
      </StackPanel>
    </DockPanel>
  </Border>
  <Button x:Name='ClipBanner' DockPanel.Dock='Top' Visibility='Collapsed' Focusable='False' Cursor='Hand' FocusVisualStyle='{x:Null}' Margin='10,8,10,0' ToolTip='Save clipboard screenshot as PNG and teleport it (Ctrl+V)'>
    <Button.Template><ControlTemplate TargetType='Button'>
      <Border x:Name='CB' Background='#18100B' BorderBrush='#4A2411' BorderThickness='1' CornerRadius='9' Padding='10,6'>
        <DockPanel>
          <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'>
            <Border Style='{StaticResource Keycap}' Background='#24130A' BorderBrush='#5B2B14'><TextBlock Text='Ctrl+V' FontSize='10' Foreground='#FF9C70'/></Border>
            <TextBlock x:Name='ClipAction' Text='save &amp; fill' FontSize='11' Foreground='#C8A08C' Margin='6,0,0,0' VerticalAlignment='Center'/>
          </StackPanel>
          <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
            <Border Width='26' Height='26' CornerRadius='5' Background='#0E0E0E' BorderBrush='#3A1E10' BorderThickness='1' Margin='0,0,10,0' ClipToBounds='True'>
              <Image x:Name='ClipThumb' Stretch='UniformToFill' RenderOptions.BitmapScalingMode='HighQuality'/>
            </Border>
            <TextBlock Text='Clipboard image' FontSize='12.5' FontWeight='SemiBold' Foreground='#F5F5F5' VerticalAlignment='Center'/>
            <TextBlock x:Name='ClipDims' FontSize='11.5' Foreground='#FF8A54' Margin='8,0,0,0' VerticalAlignment='Center'/>
            <TextBlock x:Name='ClipDest' FontSize='11' Foreground='#9B8074' Margin='6,0,0,0' VerticalAlignment='Center' MaxWidth='120' TextTrimming='CharacterEllipsis'/>
          </StackPanel>
        </DockPanel>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='CB' Property='Background' Value='#22140C'/><Setter TargetName='CB' Property='BorderBrush' Value='#FF5C1A'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Button.Template>
  </Button>
  <Border DockPanel.Dock='Bottom' Background='#0E0E0E' BorderBrush='#1D1D1D' BorderThickness='0,1,0,0' CornerRadius='0,0,13,13' Padding='12,9'>
    <DockPanel>
      <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center' Margin='8,0,0,0'>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Esc' FontSize='10' Foreground='#C8C8C8'/></Border>
        <TextBlock x:Name='FooterEsc' Text='close' FontSize='11' Foreground='#787878' Margin='4,0,0,0' VerticalAlignment='Center'/>
      </StackPanel>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
        <Border Style='{StaticResource Keycap}'><TextBlock x:Name='FooterActionKey' Text='1&#x2013;5' FontSize='10' Foreground='#C8C8C8'/></Border>
        <TextBlock x:Name='FooterAction' Text='fill' FontSize='11' Foreground='#787878' Margin='4,0,8,0' VerticalAlignment='Center'/>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Space' FontSize='10' Foreground='#C8C8C8'/></Border>
        <TextBlock Text='preview' FontSize='11' Foreground='#787878' Margin='4,0,8,0' VerticalAlignment='Center'/>
        <StackPanel x:Name='FooterMultiHint' Orientation='Horizontal' VerticalAlignment='Center'>
          <Border Style='{StaticResource Keycap}'><TextBlock Text='Ctrl+Space' FontSize='10' Foreground='#C8C8C8'/></Border>
          <TextBlock Text='multi' FontSize='11' Foreground='#787878' Margin='4,0,8,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel x:Name='FooterCopyHint' Orientation='Horizontal' VerticalAlignment='Center'>
          <Border Style='{StaticResource Keycap}'><TextBlock Text='Ctrl+C' FontSize='10' Foreground='#C8C8C8'/></Border>
          <TextBlock Text='copy' FontSize='11' Foreground='#787878' Margin='4,0,8,0' VerticalAlignment='Center'/>
        </StackPanel>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Ctrl+E' FontSize='10' Foreground='#C8C8C8'/></Border>
        <TextBlock Text='reveal' FontSize='11' Foreground='#787878' Margin='4,0,0,0' VerticalAlignment='Center'/>
      </StackPanel>
    </DockPanel>
  </Border>
  <Border x:Name='HelpPane' DockPanel.Dock='Bottom' Visibility='Collapsed' Background='#111111' BorderBrush='#2A2A2A' BorderThickness='1' CornerRadius='10' Margin='10,2,10,8' Padding='14,10'>
    <StackPanel>
      <DockPanel Margin='0,0,0,8'>
        <TextBlock DockPanel.Dock='Right' Text='F1 / Esc closes' FontSize='10.5' Foreground='#666666' VerticalAlignment='Center'/>
        <TextBlock Text='Keyboard shortcuts' FontSize='12.5' FontWeight='SemiBold' Foreground='#F5F5F5' VerticalAlignment='Center'/>
      </DockPanel>
      <UniformGrid Columns='2'>
        <StackPanel Orientation='Horizontal' Margin='0,2.5,6,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Space' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Quick Preview (img, text, zip)' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='6,2.5,0,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Ctrl+1&#x2013;5' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Filter by type / match' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='0,2.5,6,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Ctrl+Space' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Multi-select files' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='6,2.5,0,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Ctrl+V' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Save clipboard PNG' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='0,2.5,6,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Shift+Enter' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Teleport / copy folder' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='6,2.5,0,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Ctrl+Shift+C' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Copy path(s) only' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='0,2.5,6,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Ctrl+P' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Pin or unpin to top' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='6,2.5,0,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='F5 / Ctrl+R' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Rescan folders now' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='0,2.5,6,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Ctrl+O' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Open with default app' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <StackPanel Orientation='Horizontal' Margin='6,2.5,0,2.5'>
          <Border Style='{StaticResource Keycap}' MinWidth='68'><TextBlock Text='Drag row' FontSize='10' Foreground='#E0E0E0' HorizontalAlignment='Center'/></Border>
          <TextBlock Text='Drop into any app' FontSize='11' Foreground='#9A9A9A' Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
      </UniformGrid>
    </StackPanel>
  </Border>
  <Border x:Name='PreviewPane' DockPanel.Dock='Bottom' Visibility='Collapsed' Background='#111111' BorderBrush='#2A2A2A' BorderThickness='1' CornerRadius='10' Margin='10,2,10,8' Padding='12'>
    <DockPanel>
      <Border DockPanel.Dock='Left' Width='168' Height='116' CornerRadius='8' Background='#0A0A0A' BorderBrush='#262626' BorderThickness='1' Margin='0,0,14,0' ClipToBounds='True'>
        <Grid>
          <Image x:Name='PreviewImage' Stretch='Uniform' Margin='3' RenderOptions.BitmapScalingMode='HighQuality'/>
          <DockPanel x:Name='PreviewSnippetPane' Visibility='Collapsed'>
            <Border DockPanel.Dock='Top' Background='#141414' BorderBrush='#222222' BorderThickness='0,0,0,1' Padding='7,3'>
              <DockPanel>
                <TextBlock x:Name='PreviewSnippetExt' DockPanel.Dock='Right' FontSize='9.5' FontWeight='SemiBold' Foreground='#FF5C1A' VerticalAlignment='Center'/>
                <TextBlock x:Name='PreviewSnippetTitle' Text='Snippet' FontSize='9.5' Foreground='#767676' VerticalAlignment='Center'/>
              </DockPanel>
            </Border>
            <TextBlock x:Name='PreviewSnippet' FontFamily='Consolas' FontSize='9.2' Foreground='#CFCFCF' TextWrapping='Wrap' TextTrimming='CharacterEllipsis' Padding='7,5'/>
          </DockPanel>
        </Grid>
      </Border>
      <DockPanel VerticalAlignment='Stretch'>
        <DockPanel DockPanel.Dock='Bottom' Margin='0,8,0,0'>
          <TextBlock DockPanel.Dock='Right' Text='Esc closes' FontSize='10.5' Foreground='#666666' VerticalAlignment='Center'/>
          <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
            <Button x:Name='PreviewOpen' Style='{StaticResource CategoryChip}' Margin='0,0,5,0' ToolTip='Open with default app (Ctrl+O)'>Open</Button>
            <Button x:Name='PreviewCopyPath' Style='{StaticResource CategoryChip}' Margin='0,0,5,0' ToolTip='Copy file path only (Ctrl+Shift+C)'>Copy path</Button>
            <Button x:Name='PreviewFolder' Style='{StaticResource CategoryChip}' Margin='0' ToolTip='Teleport or copy parent folder (Shift+Enter)'>Folder</Button>
          </StackPanel>
        </DockPanel>
        <StackPanel VerticalAlignment='Center'>
          <TextBlock x:Name='PreviewName' FontSize='14' FontWeight='SemiBold' Foreground='#F5F5F5' TextTrimming='CharacterEllipsis'/>
          <TextBlock x:Name='PreviewMeta' FontSize='11.5' Foreground='#FF5C1A' Margin='0,3,0,0' TextTrimming='CharacterEllipsis'/>
          <Button x:Name='PreviewPathBtn' Focusable='False' Cursor='Hand' FocusVisualStyle='{x:Null}' HorizontalContentAlignment='Left' Margin='-4,4,0,0' ToolTip='Click to copy full path'>
            <Button.Template><ControlTemplate TargetType='Button'>
              <Border x:Name='PB' Background='Transparent' CornerRadius='5' Padding='4,2'>
                <TextBlock x:Name='PreviewPath' Text='{TemplateBinding Content}' FontSize='11' Foreground='#8A8A8A' TextWrapping='Wrap' MaxHeight='38' TextTrimming='CharacterEllipsis'/>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'>
                  <Setter TargetName='PB' Property='Background' Value='#1C1C1C'/>
                  <Setter TargetName='PreviewPath' Property='Foreground' Value='#D8D8D8'/>
                </Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Button.Template>
          </Button>
        </StackPanel>
      </DockPanel>
    </DockPanel>
  </Border>
  <Grid Height='314' Margin='8,6'>
    <TextBlock x:Name='Status' Foreground='{StaticResource Soft}' FontSize='13' HorizontalAlignment='Center' VerticalAlignment='Center' AutomationProperties.LiveSetting='Polite'/>
    <ListBox x:Name='List' IsTextSearchEnabled='False' AutomationProperties.Name='Recent files' KeyboardNavigation.DirectionalNavigation='Cycle'>
      <ListBox.ItemContainerStyle>
        <Style TargetType='ListBoxItem' BasedOn='{StaticResource {x:Type ListBoxItem}}'>
          <Setter Property='AutomationProperties.Name' Value='{Binding Spoken}'/>
        </Style>
      </ListBox.ItemContainerStyle>
      <ListBox.ItemTemplate><DataTemplate>
        <DockPanel Height='44' Background='Transparent'>
          <Border DockPanel.Dock='Left' Width='22' Height='22' CornerRadius='6' BorderThickness='1' Margin='0,0,10,0' VerticalAlignment='Center'>
            <Border.Style>
              <Style TargetType='Border'>
                <Setter Property='Background' Value='#161616'/>
                <Setter Property='BorderBrush' Value='#2B2B2B'/>
                <Style.Triggers>
                  <DataTrigger Binding='{Binding Checked}' Value='True'>
                    <Setter Property='Background' Value='#26130A'/>
                    <Setter Property='BorderBrush' Value='#FF5C1A'/>
                  </DataTrigger>
                  <DataTrigger Binding='{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}' Value='True'>
                    <Setter Property='Background' Value='#FF5C1A'/>
                    <Setter Property='BorderBrush' Value='#FF5C1A'/>
                  </DataTrigger>
                </Style.Triggers>
              </Style>
            </Border.Style>
            <TextBlock Text='{Binding Badge}' FontFamily='Segoe UI' FontSize='12' FontWeight='Bold' HorizontalAlignment='Center' VerticalAlignment='Center'>
              <TextBlock.Style>
                <Style TargetType='TextBlock'>
                  <Setter Property='Foreground' Value='#9E9E9E'/>
                  <Style.Triggers>
                    <DataTrigger Binding='{Binding Checked}' Value='True'>
                      <Setter Property='Foreground' Value='#FF5C1A'/>
                    </DataTrigger>
                    <DataTrigger Binding='{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}' Value='True'>
                      <Setter Property='Foreground' Value='#0B0B0B'/>
                    </DataTrigger>
                  </Style.Triggers>
                </Style>
              </TextBlock.Style>
            </TextBlock>
          </Border>
          <Border DockPanel.Dock='Left' Width='40' Height='40' CornerRadius='8' Background='#141414' BorderBrush='#262626' BorderThickness='1' Margin='0,0,12,0' VerticalAlignment='Center' ClipToBounds='True'>
            <Grid>
              <Path Data='M 1,3.5 L 7,3.5 L 9.5,6 L 19,6 L 19,16.5 L 1,16.5 Z' Stroke='#FF5C1A' Fill='#26130A' StrokeThickness='1.4' StrokeLineJoin='Round' Width='20' Height='17' HorizontalAlignment='Center' VerticalAlignment='Center'>
                <Path.Style>
                  <Style TargetType='Path'>
                    <Setter Property='Visibility' Value='Collapsed'/>
                    <Style.Triggers>
                      <DataTrigger Binding='{Binding IsFolderMode}' Value='True'><Setter Property='Visibility' Value='Visible'/></DataTrigger>
                    </Style.Triggers>
                  </Style>
                </Path.Style>
              </Path>
              <TextBlock Text='{Binding Ext}' FontFamily='Segoe UI' FontSize='9.5' FontWeight='Bold' Foreground='#5E5E5E' HorizontalAlignment='Center' VerticalAlignment='Center'>
                <TextBlock.Style>
                  <Style TargetType='TextBlock'>
                    <Setter Property='Visibility' Value='Visible'/>
                    <Style.Triggers>
                      <DataTrigger Binding='{Binding HasThumb}' Value='True'><Setter Property='Visibility' Value='Collapsed'/></DataTrigger>
                      <DataTrigger Binding='{Binding IsFolderMode}' Value='True'><Setter Property='Visibility' Value='Collapsed'/></DataTrigger>
                    </Style.Triggers>
                  </Style>
                </TextBlock.Style>
              </TextBlock>
              <Image Source='{Binding Thumb}' Stretch='Uniform' Margin='2' RenderOptions.BitmapScalingMode='HighQuality'/>
            </Grid>
          </Border>
          <StackPanel DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center' Margin='10,0,0,0'>
            <TextBlock Text='{Binding Age}' FontFamily='Segoe UI' FontSize='11.5' VerticalAlignment='Center'>
              <TextBlock.Style>
                <Style TargetType='TextBlock'>
                  <Setter Property='Foreground' Value='#767676'/>
                  <Style.Triggers>
                    <DataTrigger Binding='{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}' Value='True'>
                      <Setter Property='Foreground' Value='#B8B8B8'/>
                    </DataTrigger>
                  </Style.Triggers>
                </Style>
              </TextBlock.Style>
            </TextBlock>
            <StackPanel Orientation='Horizontal' Margin='8,0,0,0' VerticalAlignment='Center'>
              <StackPanel.Style>
                <Style TargetType='StackPanel'>
                  <Setter Property='Visibility' Value='Collapsed'/>
                  <Style.Triggers>
                    <DataTrigger Binding='{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}' Value='True'>
                      <Setter Property='Visibility' Value='Visible'/>
                    </DataTrigger>
                  </Style.Triggers>
                </Style>
              </StackPanel.Style>
              <Button Tag='Pin' Style='{StaticResource IconAction}' ToolTip='Pin / unpin (Ctrl+P)'>
                <Path Data='M 4,1 L 8,1 L 7.5,5 L 10,7 L 10,8 L 6.5,8 L 6.5,11.5 L 5.5,11.5 L 5.5,8 L 2,8 L 2,7 L 4.5,5 Z' StrokeThickness='1.1' StrokeLineJoin='Round' Stretch='Uniform' Width='11' Height='11'>
                  <Path.Style>
                    <Style TargetType='Path'>
                      <Setter Property='Stroke' Value='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Button}}'/>
                      <Setter Property='Fill' Value='Transparent'/>
                      <Style.Triggers>
                        <DataTrigger Binding='{Binding Pinned}' Value='True'>
                          <Setter Property='Stroke' Value='#FF5C1A'/>
                          <Setter Property='Fill' Value='#FF5C1A'/>
                        </DataTrigger>
                      </Style.Triggers>
                    </Style>
                  </Path.Style>
                </Path>
              </Button>
              <Button Tag='Copy' Style='{StaticResource IconAction}' Margin='4,0,0,0' ToolTip='Copy file &amp; path (Ctrl+C)'>
                <Path Data='M 3,3 L 9,3 L 9,10 L 3,10 Z M 0.5,7 L 0.5,0.5 L 6.5,0.5' Stroke='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Button}}' StrokeThickness='1.2' StrokeLineJoin='Round' Stretch='Uniform' Width='12' Height='12'/>
              </Button>
              <Button Tag='Reveal' Style='{StaticResource IconAction}' Margin='4,0,0,0' ToolTip='Reveal in Explorer (Ctrl+E)'>
                <Path Data='M 0.5,2.5 L 4.5,2.5 L 6,4 L 11.5,4 L 11.5,10.5 L 0.5,10.5 Z' Stroke='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Button}}' StrokeThickness='1.2' StrokeLineJoin='Round' Stretch='Uniform' Width='12' Height='12'/>
              </Button>
            </StackPanel>
          </StackPanel>
          <StackPanel VerticalAlignment='Center'>
            <DockPanel>
              <Border DockPanel.Dock='Left' Width='6' Height='6' CornerRadius='3' Background='#FF5C1A' VerticalAlignment='Center' Margin='0,1,6,0'>
                <Border.Style>
                  <Style TargetType='Border'>
                    <Setter Property='Visibility' Value='Collapsed'/>
                    <Style.Triggers>
                      <DataTrigger Binding='{Binding Pinned}' Value='True'><Setter Property='Visibility' Value='Visible'/></DataTrigger>
                    </Style.Triggers>
                  </Style>
                </Border.Style>
              </Border>
              <TextBlock Foreground='#F6F6F6' FontFamily='Segoe UI' FontSize='13.5' FontWeight='Medium' TextTrimming='CharacterEllipsis'
                         local:TextHighlight.Text='{Binding Name}' local:TextHighlight.Query='{Binding Query}'/>
            </DockPanel>
            <DockPanel Margin='0,2,0,0'>
              <TextBlock DockPanel.Dock='Left' FontFamily='Segoe UI' FontSize='11.5' Foreground='{StaticResource Soft}' MaxWidth='210' TextTrimming='CharacterEllipsis'
                         local:TextHighlight.Text='{Binding FolderLabel}' local:TextHighlight.Query='{Binding Query}'/>
              <TextBlock Text='{Binding SizeLabel}' FontFamily='Segoe UI' FontSize='11.5' Foreground='#767676' TextTrimming='CharacterEllipsis'/>
            </DockPanel>
          </StackPanel>
        </DockPanel>
      </DataTemplate></ListBox.ItemTemplate>
    </ListBox>
  </Grid>
</DockPanel></Border>";

        public const string Toast = "<Border" + Ns + @" x:Name='ToastCard' Margin='12' Background='#111111' BorderThickness='1' CornerRadius='10' ClipToBounds='True'>
<Border.BorderBrush>
  <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
    <GradientStop Color='#3F3F3F' Offset='0'/>
    <GradientStop Color='#262626' Offset='1'/>
  </LinearGradientBrush>
</Border.BorderBrush>
<Border.RenderTransform>
  <TranslateTransform x:Name='ToastSlide' Y='0'/>
</Border.RenderTransform>
<Border.Effect><DropShadowEffect BlurRadius='18' ShadowDepth='5' Direction='270' Opacity='0.6' Color='#000000' RenderingBias='Performance'/></Border.Effect>
<DockPanel>
  <Border x:Name='ToastBar' DockPanel.Dock='Bottom' Height='2' CornerRadius='1' Margin='10,0,10,0' Background='#FF5C1A' RenderTransformOrigin='0,0.5'>
    <Border.RenderTransform><ScaleTransform x:Name='ToastBarScale' ScaleX='1'/></Border.RenderTransform>
  </Border>
  <StackPanel Orientation='Horizontal' VerticalAlignment='Center' Margin='15,10'>
    <Border Width='7' Height='7' CornerRadius='4' Background='#FF5C1A' VerticalAlignment='Center' Margin='0,0,10,0'/>
    <TextBlock x:Name='Message' Foreground='#F5F5F5' FontFamily='Segoe UI' FontSize='13.5' FontWeight='Medium'/>
  </StackPanel>
</DockPanel></Border>";

        public const string Settings = "<StackPanel" + Ns + @" Margin='24,20,24,18'>
<StackPanel.Resources>" + Resources + @"</StackPanel.Resources>
  <DockPanel>
    <Button x:Name='TryPopup' DockPanel.Dock='Right' Focusable='False' Style='{StaticResource CategoryChip}' Margin='0' VerticalAlignment='Center' ToolTip='Open the recent files popup right now'>Open list</Button>
    <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
      <Border Width='26' Height='26' CornerRadius='7' Background='#1D1009' BorderBrush='#422010' BorderThickness='1' Margin='0,0,10,0' VerticalAlignment='Center'>
        <Path Data='M 1,1 L 5.5,5 L 1,9 M 6,1 L 10.5,5 L 6,9' Stroke='#FF5C1A' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <TextBlock FontSize='20' FontWeight='SemiBold' VerticalAlignment='Center'>File Picker Teleport</TextBlock>
      <Border Background='#171717' BorderBrush='#2D2D2D' BorderThickness='1' CornerRadius='5' Padding='7,2' Margin='10,2,0,0' VerticalAlignment='Center'>
        <TextBlock x:Name='Version' Foreground='#FF5C1A' FontSize='11' FontWeight='SemiBold'/>
      </Border>
    </StackPanel>
  </DockPanel>
  <TextBlock Foreground='{StaticResource Soft}' FontSize='13' TextWrapping='Wrap' Margin='0,6,0,16'>Press your shortcut in any file dialog to teleport recent files, type to fuzzy-filter, or drag straight out.</TextBlock>

  <Border Background='#121212' BorderThickness='1' CornerRadius='10' Padding='16,13'>
    <Border.BorderBrush>
      <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
        <GradientStop Color='#303030' Offset='0'/>
        <GradientStop Color='#202020' Offset='1'/>
      </LinearGradientBrush>
    </Border.BorderBrush>
    <StackPanel>
      <DockPanel>
        <Button x:Name='Hotkey' DockPanel.Dock='Right' MinWidth='170' TabIndex='0' VerticalAlignment='Center'/>
        <StackPanel VerticalAlignment='Center' Margin='0,0,14,0'>
          <TextBlock FontSize='14' FontWeight='SemiBold'>Global shortcut</TextBlock>
          <TextBlock Foreground='{StaticResource Soft}' FontSize='12' Margin='0,2,0,0'>Click to record a new key combo</TextBlock>
        </StackPanel>
      </DockPanel>
      <TextBlock x:Name='Error' Foreground='{StaticResource Accent}' FontSize='12' TextWrapping='Wrap' Margin='0,8,0,0' Visibility='Collapsed' AutomationProperties.LiveSetting='Assertive'/>
    </StackPanel>
  </Border>

  <Border Background='#121212' BorderThickness='1' CornerRadius='10' Padding='16,13' Margin='0,10,0,0'>
    <Border.BorderBrush>
      <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
        <GradientStop Color='#303030' Offset='0'/>
        <GradientStop Color='#202020' Offset='1'/>
      </LinearGradientBrush>
    </Border.BorderBrush>
    <StackPanel>
      <DockPanel>
        <TextBlock x:Name='FolderCount' DockPanel.Dock='Right' Foreground='{StaticResource Muted}' FontSize='12' VerticalAlignment='Center'/>
        <TextBlock FontSize='14' FontWeight='SemiBold'>Folders to look in</TextBlock>
      </DockPanel>
      <TextBlock Foreground='{StaticResource Soft}' FontSize='12' Margin='0,2,0,9'>Add, remove, drag folders here, Alt+Up/Down to reorder, or double-click to open.</TextBlock>
      <Border x:Name='FolderDropZone' Background='#0C0C0C' BorderBrush='#262626' BorderThickness='1' CornerRadius='8' Padding='4' AllowDrop='True'>
        <ListBox x:Name='Folders' Height='164' ScrollViewer.HorizontalScrollBarVisibility='Disabled' AutomationProperties.Name='Folders to look in'>
          <ListBox.ItemTemplate><DataTemplate>
            <DockPanel Background='Transparent' ToolTip='{Binding FullPath}'>
              <Path DockPanel.Dock='Left' Data='M 0.5,2.5 L 4.5,2.5 L 6,4 L 12.5,4 L 12.5,11 L 0.5,11 Z' StrokeThickness='1.3' StrokeLineJoin='Round' Width='14' Height='13' VerticalAlignment='Center' Margin='2,0,10,0'>
                <Path.Style>
                  <Style TargetType='Path'>
                    <Setter Property='Stroke' Value='#FF5C1A'/>
                    <Style.Triggers>
                      <DataTrigger Binding='{Binding Missing}' Value='True'><Setter Property='Stroke' Value='#666666'/></DataTrigger>
                    </Style.Triggers>
                  </Style>
                </Path.Style>
              </Path>
              <Border DockPanel.Dock='Right' Background='#231209' BorderBrush='#FF5C1A' BorderThickness='1' CornerRadius='4' Padding='6,1' VerticalAlignment='Center' Margin='8,0,0,0'>
                <Border.Style>
                  <Style TargetType='Border'>
                    <Setter Property='Visibility' Value='Collapsed'/>
                    <Style.Triggers>
                      <DataTrigger Binding='{Binding Missing}' Value='True'><Setter Property='Visibility' Value='Visible'/></DataTrigger>
                    </Style.Triggers>
                  </Style>
                </Border.Style>
                <TextBlock Text='Missing' FontSize='10.5' Foreground='#FF5C1A' FontWeight='SemiBold'/>
              </Border>
              <StackPanel VerticalAlignment='Center'>
                <TextBlock Text='{Binding Name}' FontSize='13' FontWeight='Medium' Foreground='#F5F5F5' TextTrimming='CharacterEllipsis'/>
                <TextBlock Text='{Binding FullPath}' FontSize='11' Foreground='#767676' TextTrimming='CharacterEllipsis' Margin='0,1,0,0'/>
              </StackPanel>
            </DockPanel>
          </DataTemplate></ListBox.ItemTemplate>
        </ListBox>
      </Border>
      <DockPanel Margin='0,10,0,0'>
        <Button x:Name='ResetFolders' DockPanel.Dock='Right' Style='{StaticResource GhostButton}'>Reset defaults</Button>
        <StackPanel Orientation='Horizontal'>
          <Button x:Name='Add' Margin='0,0,8,0'>Add folder</Button>
          <Button x:Name='Remove'>Remove</Button>
        </StackPanel>
      </DockPanel>
    </StackPanel>
  </Border>

  <Border x:Name='PinsCard' Visibility='Collapsed' Background='#121212' BorderThickness='1' CornerRadius='10' Padding='16,11' Margin='0,10,0,0'>
    <Border.BorderBrush>
      <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
        <GradientStop Color='#303030' Offset='0'/>
        <GradientStop Color='#202020' Offset='1'/>
      </LinearGradientBrush>
    </Border.BorderBrush>
    <DockPanel>
      <Button x:Name='ClearPins' DockPanel.Dock='Right' Focusable='False' Style='{StaticResource GhostButton}' Padding='10,5'>Clear all</Button>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
        <Border Width='7' Height='7' CornerRadius='3.5' Background='#FF5C1A' VerticalAlignment='Center' Margin='0,0,9,0'/>
        <TextBlock x:Name='PinCount' FontSize='13' FontWeight='Medium' Foreground='#E8E8E8' VerticalAlignment='Center'/>
      </StackPanel>
    </DockPanel>
  </Border>

  <Border Background='#121212' BorderThickness='1' CornerRadius='10' Padding='16,12' Margin='0,10,0,0'>
    <Border.BorderBrush>
      <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
        <GradientStop Color='#303030' Offset='0'/>
        <GradientStop Color='#202020' Offset='1'/>
      </LinearGradientBrush>
    </Border.BorderBrush>
    <DockPanel>
      <CheckBox x:Name='Startup' DockPanel.Dock='Right' VerticalAlignment='Center' AutomationProperties.Name='Start with Windows'/>
      <StackPanel VerticalAlignment='Center' Margin='0,0,14,0'>
        <TextBlock FontSize='14' FontWeight='SemiBold'>Start with Windows</TextBlock>
        <TextBlock Foreground='{StaticResource Soft}' FontSize='12' Margin='0,2,0,0'>Launch quietly in the system tray when you sign in</TextBlock>
      </StackPanel>
    </DockPanel>
  </Border>

  <Border Background='#0F0F0F' BorderBrush='#1F1F1F' BorderThickness='1' CornerRadius='9' Padding='13,9' Margin='0,10,0,0'>
    <StackPanel>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Space' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='preview' FontSize='11' Foreground='#7A7A7A' Margin='5,0,10,0' VerticalAlignment='Center'/>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Ctrl+Space' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='multi' FontSize='11' Foreground='#7A7A7A' Margin='5,0,10,0' VerticalAlignment='Center'/>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Shift+Enter' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='folder' FontSize='11' Foreground='#7A7A7A' Margin='5,0,10,0' VerticalAlignment='Center'/>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Ctrl+P' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='pin' FontSize='11' Foreground='#7A7A7A' Margin='5,0,0,0' VerticalAlignment='Center'/>
      </StackPanel>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center' Margin='0,6,0,0'>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Ctrl+V' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='clipboard PNG' FontSize='11' Foreground='#7A7A7A' Margin='5,0,10,0' VerticalAlignment='Center'/>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Ctrl+1&#x2013;5' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='types' FontSize='11' Foreground='#7A7A7A' Margin='5,0,10,0' VerticalAlignment='Center'/>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='Drag row' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='drop' FontSize='11' Foreground='#7A7A7A' Margin='5,0,10,0' VerticalAlignment='Center'/>
        <Border Style='{StaticResource Keycap}'><TextBlock Text='F1' FontSize='10' Foreground='#CCCCCC'/></Border>
        <TextBlock Text='all keys' FontSize='11' Foreground='#7A7A7A' Margin='5,0,0,0' VerticalAlignment='Center'/>
      </StackPanel>
    </StackPanel>
  </Border>

  <TextBlock Foreground='{StaticResource Muted}' FontSize='11.5' TextWrapping='Wrap' Margin='2,11,2,0'>Close this window anytime &#x2014; the app stays by the clock. Right-click its icon to open the list or quit.</TextBlock>
</StackPanel>";
    }
}
