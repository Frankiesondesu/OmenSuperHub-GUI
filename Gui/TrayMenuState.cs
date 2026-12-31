using System.Collections.Generic;
using System.Windows.Forms;

namespace OmenSuperHub {
  // Index static radio/check groups as the tray menu is built. Dynamic app and screen
  // lists manage their own selections. Labels can change after a language switch.
  internal sealed class TrayMenuState {
    readonly Dictionary<string, List<ToolStripMenuItem>> groups = new Dictionary<string, List<ToolStripMenuItem>>();

    internal void Add(ToolStripMenuItem item) {
      string group = item.Tag as string;
      if (group == null) return;
      List<ToolStripMenuItem> items;
      if (!groups.TryGetValue(group, out items)) groups.Add(group, items = new List<ToolStripMenuItem>());
      items.Add(item);
    }

    internal void Select(string group, string text, ToolStripMenuItem selected = null) {
      List<ToolStripMenuItem> items;
      if (!groups.TryGetValue(group, out items)) return;
      if (selected == null) {
        foreach (var item in items) {
          if (item.Text == text) { selected = item; break; }
        }
      }
      if (selected == null || !items.Contains(selected)) return;
      foreach (var item in items) {
        bool check = item == selected;
        if (item.Checked != check) item.Checked = check;
      }
    }

    internal void SetChecked(string group, string text, bool check) {
      List<ToolStripMenuItem> items;
      if (!groups.TryGetValue(group, out items)) return;
      foreach (var item in items) {
        if (item.Text == text) { item.Checked = check; return; }
      }
    }
  }
}
