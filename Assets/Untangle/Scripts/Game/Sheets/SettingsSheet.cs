namespace Untangle.Game
{
    public class SettingsSheet : SheetContent
    {
        public PillButton done;
        public override void OnOpen(App a) { base.OnOpen(a); done.Bind(Close); }
    }
}
