using System.Windows;
using System.Windows.Markup;

namespace Vk.Ui;

/// <summary>
/// Pamja e përbashkët e dritareve, si te mockup-et "Moduli Modeli": butona dhe fusha të sheshta me cepa të rrumbullakosur, zgjedhjet
/// (radio) si butona ku i zgjedhuri është i kuq, kuti me shenjë të kuqe, lista dhe shirita rrëshqitës të hollë.
/// Vendoset me <see cref="Ui.Theme"/> te çdo dritare; kontrollet mbeten ato të WPF-së, pra tastiera dhe lexuesit e ekranit punojnë njësoj.
/// </summary>
static class Theme
{
    static ResourceDictionary? _one;
    public static ResourceDictionary Styles => _one ??= (ResourceDictionary)XamlReader.Parse(Xaml);

    const string Xaml = """
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <SolidColorBrush x:Key="VkRed" Color="#B22222"/>
          <SolidColorBrush x:Key="VkSoft" Color="#FDF0F0"/>
          <SolidColorBrush x:Key="VkEdge" Color="#CFCFCF"/>
          <SolidColorBrush x:Key="VkBlue" Color="#1565C0"/>
          <SolidColorBrush x:Key="VkInk" Color="#222222"/>

          <Style TargetType="Button">
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="Button">
                <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="4" SnapsToDevicePixels="True">
                  <Grid>
                    <Border x:Name="h" Background="Black" Opacity="0" CornerRadius="3" IsHitTestVisible="False"/>
                    <ContentPresenter x:Name="c" Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" SnapsToDevicePixels="{TemplateBinding SnapsToDevicePixels}"/>
                  </Grid>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="h" Property="Opacity" Value="0.06"/></Trigger>
                  <Trigger Property="IsPressed" Value="True"><Setter TargetName="h" Property="Opacity" Value="0.15"/></Trigger>
                  <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.45"/></Trigger>
                  <Trigger Property="Tag" Value="skeda"><Setter TargetName="b" Property="CornerRadius" Value="0"/><Setter TargetName="h" Property="CornerRadius" Value="0"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>

          <Style TargetType="RadioButton">
            <Setter Property="Foreground" Value="{StaticResource VkInk}"/>
            <Setter Property="Background" Value="White"/>
            <Setter Property="BorderBrush" Value="{StaticResource VkEdge}"/>
            <Setter Property="FontSize" Value="12"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="HorizontalAlignment" Value="Left"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="RadioButton">
                <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="4" SnapsToDevicePixels="True">
                  <Grid>
                    <Border x:Name="h" Background="Black" Opacity="0" CornerRadius="3" IsHitTestVisible="False"/>
                    <ContentPresenter Margin="9,3,9,4" VerticalAlignment="Center" HorizontalAlignment="Center" RecognizesAccessKey="True"/>
                  </Grid>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="h" Property="Opacity" Value="0.06"/></Trigger>
                  <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.45"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
            <Style.Triggers>
              <Trigger Property="IsChecked" Value="True">
                <Setter Property="Background" Value="{StaticResource VkRed}"/>
                <Setter Property="BorderBrush" Value="{StaticResource VkRed}"/>
                <Setter Property="Foreground" Value="White"/>
              </Trigger>
            </Style.Triggers>
          </Style>

          <Style TargetType="CheckBox">
            <Setter Property="Foreground" Value="{StaticResource VkInk}"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="CheckBox">
                <Grid Background="Transparent">
                  <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
                  <Border x:Name="b" Width="15" Height="15" CornerRadius="3" Background="White" BorderBrush="#999999" BorderThickness="1" VerticalAlignment="Center" SnapsToDevicePixels="True">
                    <Grid>
                      <Path x:Name="v" Data="M2.6 6.6L5.4 9.4L10.4 3.6" Stroke="White" StrokeThickness="1.7" StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" Visibility="Hidden"/>
                      <Rectangle x:Name="m" Width="7" Height="1.8" Fill="White" Visibility="Hidden"/>
                    </Grid>
                  </Border>
                  <ContentPresenter x:Name="c" Grid.Column="1" Margin="7,0,0,0" VerticalAlignment="Center" RecognizesAccessKey="True"/>
                </Grid>
                <ControlTemplate.Triggers>
                  <Trigger Property="HasContent" Value="False"><Setter TargetName="c" Property="Visibility" Value="Collapsed"/></Trigger>
                  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="{StaticResource VkRed}"/></Trigger>
                  <Trigger Property="IsChecked" Value="True">
                    <Setter TargetName="b" Property="Background" Value="{StaticResource VkRed}"/><Setter TargetName="b" Property="BorderBrush" Value="{StaticResource VkRed}"/><Setter TargetName="v" Property="Visibility" Value="Visible"/>
                  </Trigger>
                  <Trigger Property="IsChecked" Value="{x:Null}">
                    <Setter TargetName="b" Property="Background" Value="{StaticResource VkRed}"/><Setter TargetName="b" Property="BorderBrush" Value="{StaticResource VkRed}"/><Setter TargetName="m" Property="Visibility" Value="Visible"/>
                  </Trigger>
                  <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>

          <Style TargetType="TextBox">
            <Setter Property="Background" Value="White"/>
            <Setter Property="BorderBrush" Value="{StaticResource VkEdge}"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="SelectionBrush" Value="{StaticResource VkBlue}"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="TextBox">
                <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="4" SnapsToDevicePixels="True">
                  <ScrollViewer x:Name="PART_ContentHost" Focusable="False" HorizontalScrollBarVisibility="Hidden" VerticalScrollBarVisibility="Hidden"/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#9A9A9A"/></Trigger>
                  <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="{StaticResource VkBlue}"/></Trigger>
                  <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.5"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>

          <Style TargetType="ComboBoxItem">
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="ComboBoxItem">
                <Border x:Name="b" Background="Transparent" Padding="9,4,9,4" SnapsToDevicePixels="True"><ContentPresenter/></Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsSelected" Value="True"><Setter Property="Foreground" Value="{StaticResource VkRed}"/><Setter Property="FontWeight" Value="SemiBold"/></Trigger>
                  <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="b" Property="Background" Value="{StaticResource VkSoft}"/></Trigger>
                  <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.5"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>

          <ControlTemplate x:Key="VkDrop" TargetType="ToggleButton">
            <Border x:Name="b" Background="White" BorderBrush="{StaticResource VkEdge}" BorderThickness="1" CornerRadius="4" SnapsToDevicePixels="True">
              <Path HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,1,7,0" Data="M0 0L3.5 3.8L7 0" Stroke="#777777" StrokeThickness="1.3"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#9A9A9A"/></Trigger>
              <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="{StaticResource VkBlue}"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>

          <Style TargetType="ComboBox">
            <Setter Property="Foreground" Value="{StaticResource VkInk}"/>
            <Setter Property="MinHeight" Value="24"/>
            <Setter Property="VerticalContentAlignment" Value="Center"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="ComboBox">
                <Grid>
                  <ToggleButton x:Name="t" Template="{StaticResource VkDrop}" Focusable="False" ClickMode="Press" IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"/>
                  <ContentPresenter x:Name="c" IsHitTestVisible="False" Margin="8,2,20,2" VerticalAlignment="Center" HorizontalAlignment="Left"
                                    Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}" ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}" ContentStringFormat="{TemplateBinding SelectionBoxItemStringFormat}"/>
                  <TextBox x:Name="PART_EditableTextBox" Visibility="Hidden" Margin="2,1,20,1" Padding="4,0,0,0" BorderThickness="0" Background="Transparent" VerticalContentAlignment="Center" IsReadOnly="{TemplateBinding IsReadOnly}"/>
                  <Popup x:Name="PART_Popup" Placement="Bottom" AllowsTransparency="True" Focusable="False" PopupAnimation="Fade" IsOpen="{TemplateBinding IsDropDownOpen}">
                    <Border Background="White" BorderBrush="{StaticResource VkEdge}" BorderThickness="1" CornerRadius="4" Padding="0,3,0,3" Margin="0,2,0,0" MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="{TemplateBinding MaxDropDownHeight}" SnapsToDevicePixels="True">
                      <ScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/></ScrollViewer>
                    </Border>
                  </Popup>
                </Grid>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsEditable" Value="True"><Setter TargetName="PART_EditableTextBox" Property="Visibility" Value="Visible"/><Setter TargetName="c" Property="Visibility" Value="Hidden"/></Trigger>
                  <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>

          <Style x:Key="VkPage" TargetType="RepeatButton">
            <Setter Property="Focusable" Value="False"/><Setter Property="IsTabStop" Value="False"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"/></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="VkThumb" TargetType="Thumb">
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="Thumb">
                <Border Background="Transparent"><Border x:Name="b" Background="#C4C4C4" CornerRadius="3" Margin="2"/></Border>
                <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#9A9A9A"/></Trigger><Trigger Property="IsDragging" Value="True"><Setter TargetName="b" Property="Background" Value="#777777"/></Trigger></ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>
          <Style TargetType="ScrollBar">
            <Setter Property="Width" Value="11"/><Setter Property="MinWidth" Value="11"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="ScrollBar">
                <Grid Background="Transparent">
                  <Track x:Name="PART_Track" IsDirectionReversed="True">
                    <Track.DecreaseRepeatButton><RepeatButton Style="{StaticResource VkPage}" Command="ScrollBar.PageUpCommand"/></Track.DecreaseRepeatButton>
                    <Track.IncreaseRepeatButton><RepeatButton Style="{StaticResource VkPage}" Command="ScrollBar.PageDownCommand"/></Track.IncreaseRepeatButton>
                    <Track.Thumb><Thumb Style="{StaticResource VkThumb}" MinHeight="28"/></Track.Thumb>
                  </Track>
                </Grid>
              </ControlTemplate>
            </Setter.Value></Setter>
            <Style.Triggers>
              <Trigger Property="Orientation" Value="Horizontal">
                <Setter Property="Width" Value="Auto"/><Setter Property="MinWidth" Value="0"/><Setter Property="Height" Value="11"/><Setter Property="MinHeight" Value="11"/>
                <Setter Property="Template"><Setter.Value>
                  <ControlTemplate TargetType="ScrollBar">
                    <Grid Background="Transparent">
                      <Track x:Name="PART_Track">
                        <Track.DecreaseRepeatButton><RepeatButton Style="{StaticResource VkPage}" Command="ScrollBar.PageLeftCommand"/></Track.DecreaseRepeatButton>
                        <Track.IncreaseRepeatButton><RepeatButton Style="{StaticResource VkPage}" Command="ScrollBar.PageRightCommand"/></Track.IncreaseRepeatButton>
                        <Track.Thumb><Thumb Style="{StaticResource VkThumb}" MinWidth="28"/></Track.Thumb>
                      </Track>
                    </Grid>
                  </ControlTemplate>
                </Setter.Value></Setter>
              </Trigger>
            </Style.Triggers>
          </Style>
        </ResourceDictionary>
        """;
}
