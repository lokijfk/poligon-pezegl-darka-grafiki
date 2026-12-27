
using Microsoft.Xaml.Behaviors;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace poligon_pezeglądarka_grafiki.View.ext;

/// <summary>Łączy pozycję menu z przyciskiem jednokrotnego wyboru.</summary>
class RadioMenuItemBehaviorX : Behavior<MenuItem>
{
    /// <summary>Właściwość zależności dla nazwy grupy.</summary>
    public static readonly DependencyProperty GroupNameProperty =
        DependencyProperty.Register(
            nameof(GroupName),
            typeof(string),
            typeof(RadioMenuItemBehaviorX),
            new PropertyMetadata(null));

    /// <summary>Właściwość zależności dla stanu zaznaczenia.</summary>
    public static readonly DependencyProperty IsCheckedProperty =
        DependencyProperty.Register(
            nameof(IsChecked),
            typeof(bool),
            typeof(RadioMenuItemBehaviorX),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Przycisk reprezentujący zaznaczenie pozycji.</summary>
    private RadioButton? _radioButton;

    /// <summary>Nazwa grupy wykluczających się opcji.</summary>
    public string GroupName
    {
        get => (string)GetValue(GroupNameProperty);
        set => SetValue(GroupNameProperty, value);
    }

    /// <summary>Stan zaznaczenia pozycji menu.</summary>
    public bool IsChecked
    {
        get => (bool)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    /// <summary>Przygotowuje przycisk wyboru i obsługę kliknięcia.</summary>
    protected override void OnAttached()
    {
        base.OnAttached();

        _radioButton = new RadioButton
        {
            IsHitTestVisible = false,
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
            GroupName = GroupName
        };

        var binding = new Binding(nameof(IsChecked))
        {
            Source = this,
            Mode = BindingMode.TwoWay
        };

        _radioButton.SetBinding(ToggleButton.IsCheckedProperty, binding);

        AssociatedObject.Icon = _radioButton;
        AssociatedObject.Click += OnMenuItemClick;
    }

    /// <summary>Odłącza obsługę kliknięcia pozycji.</summary>
    protected override void OnDetaching()
    {
        base.OnDetaching();

        if (AssociatedObject is not null)
        {
            AssociatedObject.Click -= OnMenuItemClick;
        }

        _radioButton = null;
    }

    /// <summary>Aktualizuje wybór po kliknięciu pozycji menu.</summary>
    private void OnMenuItemClick(object sender, RoutedEventArgs e)
    {
        IsChecked = true;
    }
}
