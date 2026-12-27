using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;



namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Węzeł drzewa reprezentujący jeden katalog.</summary>
public partial class TreeModel : ObservableObject
{

    #region properties

    //dodać pole "ukryty" i zaimplementować w drzewie, dodać przycisk pokazyjący okno z ukrytymi i możliwością odkrycia
    //usunąć zbędna, obiekt przystosowany do bazy danych a nie do systemu katalogów !!

    /// <summary>Katalog nadrzędny lub <see langword="null"/> dla korzenia.</summary>
    public TreeModel? Parent { get; set; } = null;// zostawiam może ułatwi nawigowanie

    /// <summary>Bezpośrednie podkatalogi widoczne w drzewie.</summary>
    public ObservableCollection<TreeModel> Children { get; set; } = [];

    /// <summary>Nazwa katalogu bez ścieżki nadrzędnej.</summary>
    [ObservableProperty]
    private string _name = string.Empty;
    /// <summary>Stan zaznaczenia węzła.</summary>
    public bool IsSelected { get; set; } = false;

    /// <summary>Określa, czy widać podkatalogi.</summary>
    [ObservableProperty]
    private bool _IsExpanded  = false;

    //public string IsRightSelected { get; set; } = string.Empty;

    /// <summary>Oznaczenie widoku przypisane do węzła.</summary>
    public string View { get; set; } = string.Empty;
    /// <summary>Ścieżka katalogu na dysku.</summary>
    [ObservableProperty]
    private string _path = string.Empty;

    /// <summary>Liczba pasujących plików bez zawartości podkatalogów.</summary>
    [ObservableProperty]
    private int _CountFiles = 0;

    #endregion properties

    #region methods

    //public void RightSelect()
    //{
    //    if (Parent != null)
    //    {
    //        GetRootNode(this).IsRightSelected = _path;
    //    }
    //    else
    //    {
    //        IsRightSelected = _path;
    //    }
    //}

    /// <summary>Łączy nazwę katalogu i jego ścieżkę.</summary>
    public override string ToString()
    {
        return this.Name + "," + this.Path;
    }

    /// <summary>Dodaje podkatalog i ustawia jego rodzica.</summary>
    public void AddChild(TreeModel child)
    {
        child.Parent = this;
        this.Children.Add(child);
    }

    /// <summary>Dołącza podkatalogi, przypisując im wspólnego rodzica.</summary>
    public void Addchild(ObservableCollection<TreeModel> treeModels)
    {
        foreach (var child in treeModels)
        {
            child.Parent = this;
            this.Children.Add(child);
        }
    }

    #endregion methods
    // to jest jakieś rozwiązanie nie najlepsze ale innego chwilowo nie mam
    /// <summary>Wyszukuje zaznaczonego potomka w poddrzewie.</summary>
    public TreeModel? GetSelectedItem(TreeModel? nodes = null)
    {
        //nie jest tu wykożystywane
        if (nodes == null) nodes = this;
        //var nodes = this.Children;
        foreach (var node in nodes.Children)
        {
            if (node.IsSelected)
            {
                //Debug.WriteLine(GetPathSelecetedNode());
                return node;

            }

            var selectedChild = GetSelectedItem(node);
            if (selectedChild != null)
                return selectedChild;
        }

        return null;
    }


    /// <summary>Zwraca ścieżkę zaznaczonego potomka lub pusty tekst, gdy nie ma zaznaczenia.</summary>
    public string GetPathSelecetedNode()
    {
        // to też jest nie potrzebne, to jest brane z path elementu
        //TreeModel tree = GetSelectedItem();
        if(GetSelectedItem() is TreeModel tree)
        //if (tree != null)
            return tree.Path;// przetestować co zwróci
        return String.Empty;
    }

    /// <summary>Zwraca bezpośredniego rodzica.</summary>
    public TreeModel? GetParent() => this.Parent;

    /// <summary>Przechodzi po rodzicach do korzenia drzewa.</summary>
    public TreeModel? GetRootNode(TreeModel item)
    {
        while (item.Parent != null)
        {
            item = item.Parent;            
        }
        return item;
    }

    /// <summary>Szuka potomka po nazwie niezależnie od wielkości liter.</summary>
    public TreeModel? FindChild(string name)
    {
        TreeModel root = this;
        foreach (var child in root.Children)
        {
            if (child.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
            var foundChild = child.FindChild(name);
            if (foundChild != null)
            {
                return foundChild;
            }
        }
        return null;
    }

    /// <summary>Wyszukuje podaną ścieżkę w bieżącym węźle i jego potomkach.</summary>
    public TreeModel? FindChildByPath(string path)
    {
        TreeModel root = this;
        if (root.Path.Equals(path, StringComparison.OrdinalIgnoreCase)) return root;
        foreach (var child in root.Children)
        {
            if (child.Path.Equals(path, StringComparison.OrdinalIgnoreCase))
            {                
                return child;
            } else if (path.StartsWith(child.Path, StringComparison.OrdinalIgnoreCase))
            { 
                var foundChild = child.FindChildByPath(path);
                if (foundChild != null)
                {                    
                    return foundChild;
                }
            }
        }        
        return null;
    }


    /// <summary>Wyszukuje wskazany obiekt wśród potomków.</summary>
    public TreeModel? FindChild(TreeModel item)
    {
        TreeModel root = this;
        foreach (var child in root.Children)
        {
            if (child.Equals(item))
            {
                return child;
            }
            var foundChild = child.FindChild(item);
            if (foundChild != null)
            {
                return foundChild;
            }
        }
        return null;
    }
    /// <summary>Szuka węzła o tej samej nazwie od korzenia drzewa.</summary>
    public TreeModel? GetSelfFromMainStream()
    {
        //TreeModel item = this;
        TreeModel? root = GetRootNode(this);
        if (root != null)
        {
            return root.FindChild(this.Name);
        }
        return null;
    }
    /// <summary>Odszukuje bieżący węzeł przez jego rodzica.</summary>
    public TreeModel? GetSelfFromParent()
    {
        //TreeModel item = this;
        //TreeModel? parent = this.Parent;
        if (this.Parent != null)
        {
            return this.Parent.FindChild(this.Name);
        }
        return null;
    }

    /// <summary>Rozpoczyna wyszukiwanie ścieżki od korzenia.</summary>
    public TreeModel? GetElementByPath(string path)
    {
        TreeModel? root = GetRootNode(this);
        if (root != null)
        {
            return root.FindChildByPath(path);
        }
        return null;
    }

    /// <summary>Buduje ścieżkę z nazw węzłów i ich przodków.</summary>
    public string GetFullPath()
    {
        TreeModel? current = this;
        //string fullPath = current.Name;
        if (current.Parent != null)
        {
            return current.Parent.GetFullPath() + "\\" + current.Name;
        }
        else
        {
            return current.Path;
        }
    }

    //public IEnumerable<TreeModel> Flatten()
    //{
    //    yield return GetRootNode(this);
    //    foreach (var child in Children)
    //    {
    //        foreach (var descendant in child.Flatten())
    //        {
    //            yield return descendant;
    //        }
    //    }
    //}


    //var foundNode = tree
    //.SelectMany(node => node.Children)
    //.SelectMany(child => child.Children)
    //.FirstOrDefault(subChild => subChild.Id == targetId);

    #region static methods
    // metody statyczne można przenieść do innego obiektu, tu raczej nie mają sensu 
    // operują na nim ale się do niego nie odwołują
    // część przestaje być urzeteczna z powodu wykozystania zachowań "behaviors" co jest bardziej praktyczne
    // dodać odnajdywanie pierszego elementu- będzie on nazwą bazy w drzewie
    /*
    public static TreeModel<T1>? GetNodeById(T1 id, IEnumerable<TreeModel<T1>> nodes)
    {
        foreach (var node in nodes)
        {
            if ((node.SelectedValue != null) &&(node.SelectedValue.Equals(id)))
                return node;

            var foundChild = GetNodeById(id, node.Children);
            if (foundChild != null)
                return foundChild;
        }
        return null;
    }

    public static TreeModel<T1>? GetSelectedNode(IEnumerable<TreeModel<T1>> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.IsSelected)
                return node;

            var selectedChild = GetSelectedNode(node.Children);
            if (selectedChild != null)
                return selectedChild;
        }

        return null;
    }

    public static void ExpandParentNodes(TreeModel<T1> node)
    {
        if (node.Parent != null)
        {
            node.Parent.IsExpanded = true;
            ExpandParentNodes(node.Parent);
        }
    }

    public static void ToggleExpanded(IEnumerable<TreeModel<T1>> nodes, bool isExpanded)
    {
        foreach (var node in nodes)
        {
            node.IsExpanded = isExpanded;
            ToggleExpanded(node.Children, isExpanded);
        }
    }
    */
    #endregion static methods

}
/*
public class TreeModel : TreeModel<Guid>
{
}

/// spłaszczanie drzewa na potrzeby linq
public static IEnumerable<T> Flatten<T>(this IEnumerable<T> nodes, Func<T, IEnumerable<T>> childrenSelector)
{
    foreach (var node in nodes)
    {
        yield return node;
        var children = childrenSelector(node);
        if (children != null)
        {
            foreach (var child in Flatten(children, childrenSelector))
            {
                yield return child;
            }
        }
    }
}

    public IEnumerable<Node> Flatten()
    {
        yield return this;//tu dać root
        foreach (var child in Children)
        {
            foreach (var descendant in child.Flatten())
            {
                yield return descendant;
            }
        }
    }
*/