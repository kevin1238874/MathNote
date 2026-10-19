using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MathNote.Desktop;

internal enum ContextualObjectKind
{
    Ink,
    Text,
    Equation,
    Image,
    Geometry,
    Graph,
    ThreeD,
    Statistics
}

internal sealed class ContextualActionEventArgs(string action, string? value = null) : EventArgs
{
    public string Action { get; } = action;
    public string? Value { get; } = value;
}

/// <summary>A compact, keyboard accessible command bar shown next to the current selection.</summary>
internal sealed class ContextualFloatingBar : Border
{
    private readonly StackPanel _content = new() { Orientation = Orientation.Horizontal };

    public event EventHandler<ContextualActionEventArgs>? ActionInvoked;

    public ContextualFloatingBar(ContextualObjectKind kind, string label, bool locked, bool hasHighlights,
        bool aspectLocked = true)
    {
        CornerRadius = new CornerRadius(13);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(7, 6, 7, 6);
        SnapsToDevicePixels = true;
        Focusable = false;
        SetResourceReference(BackgroundProperty, "SurfaceElevatedBrush");
        SetResourceReference(BorderBrushProperty, "SurfaceBorderBrush");
        Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            Color = Color.FromRgb(15, 23, 42), BlurRadius = 18, ShadowDepth = 4, Opacity = 0.18
        };
        Child = _content;
        AutomationProperties.SetName(this, $"{label} contextual toolbar");

        var title = new TextBlock
        {
            Text = label,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 125,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(4, 0, 8, 0)
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        _content.Children.Add(title);
        AddSeparator();

        if (kind is ContextualObjectKind.Ink or ContextualObjectKind.Text or ContextualObjectKind.Geometry)
        {
            AddColour("#111827", "Black");
            AddColour("#2563EB", "Blue");
            AddColour("#DC2626", "Red");
            AddColour("#059669", "Green");
            AddColour("#F59E0B", "Amber");
            AddSeparator();
        }

        if (kind == ContextualObjectKind.Ink)
        {
            AddButton("−", "Thinner", "thinner");
            AddButton("+", "Thicker", "thicker");
            if (hasHighlights) AddButton("◇", "Remove highlight", "remove-highlight");
            AddButton("Shape", "Recognize as a shape", "recognize", textButton: true);
        }
        else if (kind is ContextualObjectKind.Text or ContextualObjectKind.Equation)
        {
            AddButton("Edit", "Edit content", "edit", textButton: true);
            AddButton("A−", "Decrease text size", "smaller", textButton: true);
            AddButton("A+", "Increase text size", "larger", textButton: true);
            if (kind == ContextualObjectKind.Equation)
            {
                AddButton("TeX", "Copy TeX", "copy-tex", textButton: true);
                AddButton("CAS", "Send equation to CAS", "send-cas", textButton: true);
            }
        }
        else if (kind == ContextualObjectKind.Image)
        {
            AddButton("Crop 0", "Reset crop", "reset-crop", textButton: true);
            AddButton("↻", "Rotate 90 degrees", "rotate");
            AddButton(aspectLocked ? "🔗" : "⛓", aspectLocked ? "Unlock aspect ratio" : "Lock aspect ratio", "aspect");
        }
        else if (kind == ContextualObjectKind.Geometry)
        {
            AddButton("Aa", "Show or hide label", "label", textButton: true);
            AddButton("−", "Thinner or smaller", "thinner");
            AddButton("+", "Thicker or larger", "thicker");
            AddButton("Name", "Rename object", "rename", textButton: true);
        }
        else if (kind is ContextualObjectKind.Graph or ContextualObjectKind.ThreeD or ContextualObjectKind.Statistics)
        {
            AddButton("Edit", $"Edit {label}", "edit", textButton: true);
        }

        AddSeparator();
        if (kind != ContextualObjectKind.Ink)
            AddButton(locked ? "🔓" : "🔒", locked ? "Unlock" : "Lock", "lock");
        AddButton("⧉", "Duplicate", "duplicate");
        AddButton("×", "Delete", "delete", destructive: true);

        Opacity = 0;
        RenderTransform = new TranslateTransform(0, 8);
        Loaded += (_, _) =>
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            ((TranslateTransform)RenderTransform).BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(140))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        };
    }

    private void AddColour(string value, string name)
    {
        var swatch = new Ellipse
        {
            Width = 17, Height = 17,
            Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)),
            Stroke = Brushes.White, StrokeThickness = 1,
            Focusable = false
        };
        AddButton(swatch, $"Set colour to {name}", "colour", value);
    }

    private void AddButton(object content, string accessibleName, string action, string? value = null,
        bool textButton = false, bool destructive = false)
    {
        var button = new Button
        {
            Content = content,
            MinWidth = textButton ? 44 : 32,
            Height = 32,
            Padding = textButton ? new Thickness(9, 0, 9, 0) : new Thickness(5),
            Margin = new Thickness(2, 0, 2, 0),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Focusable = false,
            ToolTip = accessibleName,
            Tag = (action, value)
        };
        button.SetResourceReference(Button.BackgroundProperty, "SurfaceSubtleBrush");
        button.SetResourceReference(Button.BorderBrushProperty, "SurfaceBorderBrush");
        button.SetResourceReference(Button.ForegroundProperty,
            destructive ? "DangerBrush" : "TextPrimaryBrush");
        AutomationProperties.SetName(button, accessibleName);
        button.Click += (_, _) => ActionInvoked?.Invoke(this, new ContextualActionEventArgs(action, value));
        _content.Children.Add(button);
    }

    private void AddSeparator()
    {
        var separator = new Border { Width = 1, Margin = new Thickness(5, 4, 5, 4) };
        separator.SetResourceReference(BackgroundProperty, "SurfaceBorderBrush");
        _content.Children.Add(separator);
    }
}
