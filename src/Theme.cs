namespace FilePickerTeleport
{
    internal static class Theme
    {
        private const string Ns = " xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";

        // Black, white, one accent.
        private const string Resources = @"
  <SolidColorBrush x:Key='Accent' Color='#FF5C1A'/>
  <SolidColorBrush x:Key='Soft' Color='#A3A3A3'/>
  <SolidColorBrush x:Key='{x:Static SystemColors.ControlBrushKey}' Color='#0B0B0B'/>
  <Style TargetType='TextBlock'><Setter Property='Foreground' Value='White'/><Setter Property='FontFamily' Value='Segoe UI'/><Setter Property='FontSize' Value='14'/></Style>
  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='White'/><Setter Property='FontFamily' Value='Segoe UI'/><Setter Property='FontSize' Value='14'/>
    <Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='B' Background='#1C1C1C' BorderBrush='#3A3A3A' BorderThickness='1' CornerRadius='8' Padding='14,8'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#2A2A2A'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#FF5C1A'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.4'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ListBoxItem'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
      <Border x:Name='B' Background='Transparent' BorderBrush='Transparent' BorderThickness='3,0,0,0' CornerRadius='6' Padding='9,7'><ContentPresenter/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsSelected' Value='True'><Setter TargetName='B' Property='Background' Value='#1F1F1F'/><Setter TargetName='B' Property='BorderBrush' Value='#FF5C1A'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ListBox'><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Foreground' Value='White'/><Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/></Style>
  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='White'/><Setter Property='FontFamily' Value='Segoe UI'/><Setter Property='FontSize' Value='14'/>
    <Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center' Background='Transparent'>
        <Border x:Name='Box' Width='18' Height='18' Background='#1C1C1C' BorderBrush='#4A4A4A' BorderThickness='1' CornerRadius='4' Margin='0,0,10,0' VerticalAlignment='Center'>
          <Path x:Name='Check' Data='M 3.5,8.5 L 7,12 L 13.5,5' Stroke='White' StrokeThickness='2' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Visibility='Collapsed'/>
        </Border>
        <ContentPresenter VerticalAlignment='Center'/>
      </StackPanel>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='Background' Value='#2A2A2A'/><Setter TargetName='Box' Property='BorderBrush' Value='#737373'/></Trigger>
        <Trigger Property='IsChecked' Value='True'><Setter TargetName='Box' Property='Background' Value='#FF5C1A'/><Setter TargetName='Box' Property='BorderBrush' Value='#FF5C1A'/><Setter TargetName='Check' Property='Visibility' Value='Visible'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='White'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Background' Value='#0B0B0B'/>
    <Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
      <Grid Background='{TemplateBinding Background}'>
        <Track x:Name='PART_Track' IsDirectionReversed='True' Margin='2'>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
            <Border x:Name='T' Background='#3A3A3A' CornerRadius='3'/>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='T' Property='Background' Value='#5A5A5A'/></Trigger>
              <Trigger Property='IsDragging' Value='True'><Setter TargetName='T' Property='Background' Value='#FF5C1A'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </Grid>
    </ControlTemplate></Setter.Value></Setter>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/><Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='10'/><Setter Property='MinHeight' Value='10'/>
        <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
          <Grid Background='{TemplateBinding Background}'>
            <Track x:Name='PART_Track' IsDirectionReversed='False' Margin='2'>
              <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
                <Border x:Name='T' Background='#3A3A3A' CornerRadius='3'/>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='T' Property='Background' Value='#5A5A5A'/></Trigger>
                  <Trigger Property='IsDragging' Value='True'><Setter TargetName='T' Property='Background' Value='#FF5C1A'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate></Setter.Value></Setter>
      </Trigger>
    </Style.Triggers>
  </Style>";

        public const string Popup = "<Border" + Ns + @" Background='#0B0B0B' BorderBrush='#333333' BorderThickness='1' CornerRadius='14' Padding='12'>
<Border.Resources>" + Resources + @"</Border.Resources>
<DockPanel>
  <DockPanel DockPanel.Dock='Top' Margin='12,4,12,10'>
    <Border x:Name='FilterBadge' DockPanel.Dock='Right' Background='#1C1C1C' BorderBrush='#FF5C1A' BorderThickness='1' CornerRadius='6' Padding='8,2' Visibility='Collapsed' VerticalAlignment='Center'>
      <TextBlock x:Name='FilterText' FontSize='12' Foreground='White'/>
    </Border>
    <TextBlock x:Name='Title' FontSize='16' FontWeight='SemiBold' VerticalAlignment='Center'/>
  </DockPanel>
  <TextBlock x:Name='Footer' DockPanel.Dock='Bottom' FontSize='12' Foreground='{StaticResource Soft}' Margin='12,10,12,2'/>
  <Grid Height='290'>
    <TextBlock x:Name='Status' Foreground='{StaticResource Soft}' HorizontalAlignment='Center' VerticalAlignment='Center' AutomationProperties.LiveSetting='Polite'/>
    <ListBox x:Name='List' IsTextSearchEnabled='False' AutomationProperties.Name='Recent files' KeyboardNavigation.DirectionalNavigation='Cycle'>
      <ListBox.ItemContainerStyle><Style TargetType='ListBoxItem' BasedOn='{StaticResource {x:Type ListBoxItem}}'><Setter Property='AutomationProperties.Name' Value='{Binding Spoken}'/></Style></ListBox.ItemContainerStyle>
      <ListBox.ItemTemplate><DataTemplate>
        <DockPanel Height='42' Background='Transparent'>
          <TextBlock DockPanel.Dock='Left' Text='{Binding Number}' Foreground='{StaticResource Accent}' FontFamily='Segoe UI' FontSize='14' FontWeight='SemiBold' Width='20' VerticalAlignment='Center'/>
          <Image DockPanel.Dock='Left' Source='{Binding Thumb}' Width='42' Height='42' Margin='0,0,12,0' RenderOptions.BitmapScalingMode='HighQuality'/>
          <StackPanel VerticalAlignment='Center'>
            <TextBlock Text='{Binding Name}' Foreground='White' FontFamily='Segoe UI' FontSize='14' TextTrimming='CharacterEllipsis'/>
            <TextBlock Text='{Binding Detail}' FontFamily='Segoe UI' FontSize='12' Foreground='{StaticResource Soft}' TextTrimming='CharacterEllipsis'/>
          </StackPanel>
        </DockPanel>
      </DataTemplate></ListBox.ItemTemplate>
    </ListBox>
  </Grid>
</DockPanel></Border>";

        public const string Toast = "<Border" + Ns + @" Background='#0B0B0B' BorderBrush='#333333' BorderThickness='1' CornerRadius='10' Padding='18,12'>
<TextBlock x:Name='Message' Foreground='White' FontFamily='Segoe UI' FontSize='14'/></Border>";

        public const string Settings = "<StackPanel" + Ns + @" Margin='28'>
<StackPanel.Resources>" + Resources + @"</StackPanel.Resources>
  <TextBlock FontSize='22' FontWeight='SemiBold'>File Picker Teleport</TextBlock>
  <TextBlock Foreground='{StaticResource Soft}' TextWrapping='Wrap' Margin='0,6,0,0'>When an app asks you to pick a file, press the shortcut. Choose one of your 5 newest files, or type to filter, then press Enter.</TextBlock>
  <TextBlock FontWeight='SemiBold' Margin='0,24,0,8'>Shortcut</TextBlock>
  <Button x:Name='Hotkey' HorizontalAlignment='Left' MinWidth='200'/>
  <TextBlock x:Name='Error' Foreground='{StaticResource Accent}' FontSize='12' TextWrapping='Wrap' Margin='0,6,0,0' AutomationProperties.LiveSetting='Assertive'/>
  <TextBlock FontWeight='SemiBold' Margin='0,16,0,8'>Folders to look in</TextBlock>
  <Border BorderBrush='#333333' BorderThickness='1' CornerRadius='8' Padding='4'><ListBox x:Name='Folders' Height='180' ScrollViewer.HorizontalScrollBarVisibility='Auto' AutomationProperties.Name='Folders to look in'/></Border>
  <StackPanel Orientation='Horizontal' Margin='0,10,0,0'>
    <Button x:Name='Add' Margin='0,0,10,0'>Add folder</Button>
    <Button x:Name='Remove'>Remove selected</Button>
  </StackPanel>
  <CheckBox x:Name='Startup' Margin='0,24,0,0' Foreground='White' FontFamily='Segoe UI' FontSize='14' VerticalContentAlignment='Center'>Start with Windows</CheckBox>
  <TextBlock Foreground='{StaticResource Soft}' FontSize='12' TextWrapping='Wrap' Margin='0,20,0,0'>You can close this window. The app stays by the clock. Right-click its icon to quit.</TextBlock>
  <TextBlock x:Name='Version' Foreground='#5A5A5A' FontSize='11' Margin='0,8,0,0'/>
</StackPanel>";
    }
}
