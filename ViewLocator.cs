using Akane.ViewModels;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Akane;

[RequiresUnreferencedCode("Convention-based view lookup uses reflection.")]
public class ViewLocator : IDataTemplate
{
    private readonly Dictionary<Type, Type?> _viewTypes = new();

    // Each window supplies its own namespace while sharing the same page instance.
    public string ViewNamespace { get; set; } = "Akane.Views";

    public bool Match(object? data)
    {
        return data is ViewModelBase && ResolveView(data.GetType()) != null;
    }

    public Control? Build(object? data)
    {
        if (data == null)
        {
            return null;
        }

        var viewType = ResolveView(data.GetType());
        if (viewType == null)
        {
            return null;
        }

        return (Control)Activator.CreateInstance(viewType)!;
    }

    private Type? ResolveView(Type viewModelType)
    {
        if (_viewTypes.TryGetValue(viewModelType, out var cachedType))
        {
            return cachedType;
        }

        var viewName = viewModelType.Name.Replace("ViewModel", "View", StringComparison.Ordinal);
        var viewType = typeof(ViewLocator).Assembly.GetType($"{ViewNamespace}.{viewName}");
        if (viewType != null && (!typeof(Control).IsAssignableFrom(viewType) || viewType.IsAbstract))
        {
            viewType = null;
        }

        _viewTypes.Add(viewModelType, viewType);
        return viewType;
    }
}
