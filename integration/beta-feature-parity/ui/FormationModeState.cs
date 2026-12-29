namespace Sest.UiFixes
{
    public enum FormationLayout { Enhanced, Mno, Stock }

    // UI events request a mode change. The controller commits it on its next
    // update, after the routed click has finished traversing the old controls.
    // Enhanced is Group Manager's own layout; Mno (FormationBoard.cs) and Stock
    // both stand in the game's own window, with Group Manager's panel detached.
    public sealed class FormationModeState
    {
        readonly bool author;
        public FormationModeState(bool author = true) { this.author = author; Restore(null); }
        public FormationLayout Layout { get; private set; }
        public FormationLayout? Pending { get; private set; }
        public bool Stock { get { return Layout != FormationLayout.Enhanced; } }
        public bool Mno { get { return Layout == FormationLayout.Mno; } }
        public FormationLayout Next { get { return After(Pending ?? Layout); } }

        // Without Group Manager there is no enhanced layout: MNO's or the stock one.
        FormationLayout After(FormationLayout layout)
        {
            if (layout == FormationLayout.Enhanced) return FormationLayout.Mno;
            if (layout == FormationLayout.Mno) return FormationLayout.Stock;
            return author ? FormationLayout.Enhanced : FormationLayout.Mno;
        }

        public void Restore(string value)
        {
            string text = value == null ? "" : value.Trim();
            Layout = text == "stock" ? FormationLayout.Stock : text == "mno" || !author ? FormationLayout.Mno : FormationLayout.Enhanced;
            Pending = null;
        }
        public void Toggle() { Pending = Next; }
        public void Request(FormationLayout layout) { Pending = layout; }
        public bool Commit()
        {
            if (!Pending.HasValue) return false;
            bool changed = Layout != Pending.Value;
            Layout = Pending.Value; Pending = null;
            return changed;
        }
        public string Encode() { return Encode(Layout); }
        public static string Encode(FormationLayout layout)
        {
            return layout == FormationLayout.Stock ? "stock" : layout == FormationLayout.Mno ? "mno" : "enhanced";
        }
        public static string Label(FormationLayout layout)
        {
            return layout == FormationLayout.Stock ? "Stock UI" : layout == FormationLayout.Mno ? "MNO UI" : "Enhanced UI";
        }
    }
}
