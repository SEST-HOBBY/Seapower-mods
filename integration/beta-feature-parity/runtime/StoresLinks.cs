using System;
using Noesis;

namespace Sest.RuntimeFixes;

// Preserve each editor's own command, permissions and selected ammunition.
internal static class StoresLinks
{
    internal static void Install()
    {
        EventManager.RegisterClassHandler(typeof(TextBlock),UIElement.MouseEnterEvent,new MouseEventHandler(Enter));
    }
    private static object Property(object item,string name) =>
        item?.GetType().GetProperty(name,Api.All)?.GetValue(item,null);
    internal static object Command(object row,string text,out object parameter)
    {
        parameter=null;
        if (string.IsNullOrWhiteSpace(text)) return null;
        switch(row?.GetType().FullName)
        {
            case "SeapowerUI.ViewModels.MissionEditorStoresViewModel+AmmunitionEntry":
                if (text!=Property(row,"DisplayedAmmoName") as string) return null;
                object owner=row.GetType().GetField("_viewModel",Api.All)?.GetValue(row);
                if (!Equals(Property(owner,"HasWeaponInfo"), true)) return null;
                parameter=row;
                return Property(owner,"OpenWeaponInfoCommand");
            case "DynamicCampaignMod.UI.Kit.StoresRow":
                if (text!=Property(row,"Name") as string || !Equals(Property(row,"InfoVisibility"),Visibility.Visible)) return null;
                return Property(row,"InfoCommand");
            default: return null;
        }
    }
    private static void Enter(object sender,MouseEventArgs args)
    {
        if (!(sender is TextBlock t) || NoesisTeardown.InProgress) return;
        try {
            if(Command(t.DataContext,t.Text,out _)==null || t.TextDecorations!=TextDecorations.None) return;
            for(DependencyObject p=VisualTreeHelper.GetParent(t);p!=null;p=VisualTreeHelper.GetParent(p))
                if(p is Button) return;
            t.TextDecorations=TextDecorations.Underline;
            t.MouseLeave+=Leave;
            t.PreviewMouseLeftButtonUp+=Open;
        }catch(Exception ex){Api.LogFailure("Store link hover",ex);}
    }
    private static void Leave(object sender,MouseEventArgs args)
    {
        if (!(sender is TextBlock t) || NoesisTeardown.InProgress) return;
        t.MouseLeave-=Leave;
        t.PreviewMouseLeftButtonUp-=Open;
        t.ClearValue(TextBlock.TextDecorationsProperty);
    }
    private static void Open(object sender,MouseButtonEventArgs args)
    {
        if(args.Handled || NoesisTeardown.InProgress || !(sender is TextBlock t)) return;
        try {
            var command=Command(t.DataContext,t.Text,out var parameter);
            if(command==null) return;
            var contract=command.GetType().GetInterface("System.Windows.Input.ICommand");
            if(contract==null || !Equals(contract.GetMethod("CanExecute").Invoke(command,new[]{parameter}),true)) return;
            args.Handled=true;
            contract.GetMethod("Execute").Invoke(command,new[]{parameter});
        }catch(Exception ex){Api.LogFailure("Store link open",ex);}
    }
}
