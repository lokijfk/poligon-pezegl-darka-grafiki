using Microsoft.Xaml.Behaviors;
using System.Windows;
using System;


namespace poligon_pezeglądarka_grafiki.View.ext;
//klasa pobrana z google podpowiadana przez AI
/// <summary>Wiąże załadowanie kontrolki z akcją przekazaną przez widok.</summary>
public class CallBcMethodBehavior : Behavior<FrameworkElement>
{
    // Definicja DependencyProperty przechowującej Action (metodę z code-behind)
    /// <summary>Rejestracja właściwości zależności przechowującej akcję.</summary>
    public static readonly DependencyProperty MethodActionProperty =
        DependencyProperty.Register("MethodAction", typeof(Action), typeof(CallBcMethodBehavior), new PropertyMetadata(null));

    /// <summary>Akcja wywoływana po załadowaniu kontrolki.</summary>
    public Action MethodAction
    {
        get => (Action)GetValue(MethodActionProperty);
        set => SetValue(MethodActionProperty, value);
    }

    /// <summary>Podłącza obsługę załadowania elementu.</summary>
    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.Loaded += OnLoaded;
    }

    /// <summary>Odłącza obsługę załadowania elementu.</summary>
    protected override void OnDetaching()
    {
        AssociatedObject.Loaded -= OnLoaded;
        base.OnDetaching();
    }

    /// <summary>Wywołuje przypisaną akcję.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Wywołanie metody z code-behind, jeśli została przypisana
        MethodAction?.Invoke();
    }
}
