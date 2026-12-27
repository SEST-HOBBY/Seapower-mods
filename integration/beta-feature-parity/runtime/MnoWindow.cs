using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Noesis;
using SeaPower;
using SeapowerUI;
using GameWindow = SeapowerUI.Window;

namespace Sest.RuntimeFixes;

// The view models of MNO's own tool windows. Each window needs a type of its
// own: the game picks the window's template by it, and Pop-Out Windows
// remembers by its name whether the window was popped out.
public abstract class MnoWindowModel : INotifyPropertyChanged
{
    private string title;
    protected MnoWindowModel(string title) { this.title = title; }
    public event PropertyChangedEventHandler PropertyChanged;
    public string Title
    {
        get => title;
        set
        {
            if (title == value) return;
            title = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
        }
    }
}
public sealed class MnoContactsViewModel : MnoWindowModel { public MnoContactsViewModel() : base("Contacts") { } }
public sealed class MnoStrikeViewModel : MnoWindowModel { public MnoStrikeViewModel() : base("Strike planner") { } }

// One of MNO's own tool windows during a mission: a window of the game
// (SeapowerUI.Window in the mission view's WindowHost, so it drags, resizes,
// closes and looks as the game's own do), which R.A.T.S. Pop-Out Windows can
// move to another screen (PopOutBridge). It keeps its place and size in a small
// file beside the F11 window's. The content is one element made by `build`
// each time the game makes the window anew.
//
// Everything runs in Tick, on GameMain.Update. A click in a popped-out window
// arrives from the desktop's message handler, so handlers in the content only
// note what was asked; the owner acts on it in its next Tick.
internal sealed class MnoWindow
{
    private static readonly List<MnoWindow> all = new List<MnoWindow>();
    private const string Xaml = "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:local='clr-namespace:SeapowerUI' xmlns:sest='clr-namespace:Sest.RuntimeFixes;assembly=SEST.RuntimeFixes'>{0}</ResourceDictionary>";
    private const string TemplateXaml = "<DataTemplate DataType='{{x:Type sest:{0}}}'><local:Window Header='{{Binding Title}}' Width='{1}' Height='{2}' MinWidth='100' MinHeight='100' X='12' Y='120' AnchorRight='False' AnchorBottom='False' Draggable='True' CanResize='True' HorizontalAlignment='Left' VerticalAlignment='Top' HorizontalContentAlignment='Stretch' VerticalContentAlignment='Stretch'><Grid x:Name='SestToolHost' ClipToBounds='True'/></local:Window></DataTemplate>";

    private static ResourceDictionary templates;

    internal readonly MnoWindowModel Model;
    private readonly string file;
    private readonly Func<CostWindowState> defaults;
    private readonly Func<FrameworkElement> build;
    private readonly Action closedByPlayer, dropped;

    private FrameworkElement root;
    private WindowHost home;
    private GameWindow window;
    private Grid host;
    private CostWindowState state;
    private string path, lastSaved;
    private bool shown;
    private double nextSave;

    internal MnoWindow(MnoWindowModel model, string file, Func<CostWindowState> defaults, Func<FrameworkElement> build, Action dropped, Action closedByPlayer)
    {
        Model = model; this.file = file; this.defaults = defaults; this.build = build; this.dropped = dropped; this.closedByPlayer = closedByPlayer;
        all.Add(this);
    }

    internal static bool AnyMouseOver
    {
        get
        {
            foreach (var w in all) if (w.shown && w.window != null && w.window.IsVisible && w.window.IsMouseOver) return true;
            return false;
        }
    }

    internal bool Visible => shown && window != null && host != null;

    // The width and height the content has to itself.
    internal float ContentWidth => host == null ? 0 : host.ActualWidth;

    // The markup of every tool window; the binding test reads it too.
    internal static string Markup()
    {
        string both = string.Format(TemplateXaml, nameof(MnoContactsViewModel), "760", "520") + string.Format(TemplateXaml, nameof(MnoStrikeViewModel), "620", "520");
        return string.Format(Xaml, both);
    }

    // True once the game's window system is ready and MNO's templates are in it.
    internal static bool Prepare()
    {
        if (!NativeCombatSurface.EnsureReady(true)) return false;
        if (templates != null) return true;
        GUI.RegisterType(typeof(MnoContactsViewModel));
        GUI.RegisterType(typeof(MnoStrikeViewModel));
        templates = GUI.ParseXaml(Markup()) as ResourceDictionary;
        if (templates == null) throw new InvalidOperationException("the tool windows' template could not be read");
        return true;
    }

    private static void Register(FrameworkElement target)
    {
        if (target != null && !target.Resources.MergedDictionaries.Contains(templates)) target.Resources.MergedDictionaries.Add(templates);
    }

    // Opens, keeps or closes the window. True when the content is on screen.
    internal bool Tick(bool open, double now)
    {
        if (NoesisTeardown.InProgress) { Forget(); return false; }
        if (!open) { Close(); return false; }
        if (!Prepare()) return false;
        PopOutBridge.EnsureBound();
        var view = Globals._mainGameViewModel == null ? null : Globals._mainGameViewModel.RootControl;
        if (!ReferenceEquals(root, view))
        {
            Close();
            root = view;
            home = root == null ? null : NativeCombatSurface.Host(root);
            Load();
            Register(root);
        }
        if (root == null || home == null) return false;
        Register(PopOutBridge.Root);
        if (!shown)
        {
            if (PopOutBridge.HostOpening(home, Model)) home.Windows.Add(Model);
            shown = true;
        }
        else if (!home.Windows.Contains(Model) && !PopOutBridge.Contains(Model))
        {
            shown = false;
            Drop();
            closedByPlayer?.Invoke();
            return false;
        }
        bool popped = PopOutBridge.Contains(Model);
        var where = popped ? PopOutBridge.Root : root;
        if (window == null || where == null || !window.IsDescendantOf(where))
        {
            Drop();
            var found = where == null ? null : NativeCombatSurface.Walk(where).OfType<GameWindow>().FirstOrDefault(w => ReferenceEquals(w.DataContext, Model));
            if (found == null) return false;
            var inner = NativeCombatSurface.Walk(found).OfType<Grid>().FirstOrDefault(g => g.Name == "SestToolHost");
            if (inner == null) return false;       // its template is not applied yet
            window = found;
            host = inner;
            host.Children.Clear();
            host.Children.Add(build());
            if (!popped) Bounds(true);
            PopOutBridge.Decorate(window);
        }
        if (!popped)
        {
            Bounds(false);
            if (now >= nextSave)
            {
                nextSave = now + 1;
                Save();
            }
        }
        return true;
    }

    private void Load()
    {
        path = System.IO.Path.Combine(Folder, file);
        state = defaults();
        try { if (File.Exists(path)) state = CostWindowState.Parse(File.ReadAllText(path), defaults()); }
        catch (Exception ex) { Api.LogFailure(Model.Title + " window: its saved place could not be read; the usual one is used", ex); }
        lastSaved = state.Encode();
    }

    internal static string Folder => System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Triassic Games", "Sea Power", "SEST");

    private void Bounds(bool first)
    {
        if (root.ActualWidth <= 0 || root.ActualHeight <= 0) return;
        if (!first) { state.X = window.X; state.Y = window.Y; state.Width = window.Width; state.Height = window.Height; }
        var area = new CostBounds(8f, 8f, root.ActualWidth - 8f, root.ActualHeight - 8f);
        state.Fit(area, false);
        if (window.MaxWidth != area.Width) window.MaxWidth = area.Width;
        if (window.MaxHeight != area.Height) window.MaxHeight = area.Height;
        if (window.Width != state.Width) window.Width = state.Width;
        if (window.Height != state.Height) window.Height = state.Height;
        if (window.X != state.X) window.X = state.X;
        if (window.Y != state.Y) window.Y = state.Y;
    }

    private void Save()
    {
        string text = state?.Encode();
        if (text == null || text == lastSaved) return;
        state.Positioned = true;
        state.Save(path);
        lastSaved = text;
    }

    private void Drop()
    {
        if (window == null && host == null) return;
        window = null;
        host = null;
        dropped?.Invoke();
    }

    internal void Close()
    {
        if (!shown) return;
        shown = false;
        if (!PopOutBridge.Contains(Model) && window != null) Save();
        home?.Windows.Remove(Model);
        PopOutBridge.Remove(Model);
        Drop();
    }

    // The game is taking its windows down: touch nothing of theirs.
    internal void Forget()
    {
        shown = false;
        Drop();
        home = null;
        root = null;
    }

    internal static void ForgetAll() { foreach (var w in all) w.Forget(); }
}
