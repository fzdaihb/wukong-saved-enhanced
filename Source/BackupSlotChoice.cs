using System;
using System.Collections.Generic;
using System.Linq;

namespace WuKong_Saved_Backup_Recover
{
    // Backup picker only. Keep the original file object so the displayed index
    // never determines which slot is written, even after sorting or a time tie.
    public sealed class BackupSlotChoice
    {
        public SlotFile File { get; private set; }
        public bool IsCurrent { get; private set; }
        public bool IsTiedLatest { get; private set; }
        public string Label
        {
            get
            {
                return "第" + File.Number + "档" +
                    (IsCurrent ? "（当前）" : IsTiedLatest ? "（并列最新）" : "");
            }
        }

        private BackupSlotChoice(SlotFile file, bool current, bool tied)
        {
            File = file;
            IsCurrent = current;
            IsTiedLatest = tied;
        }

        public override string ToString()
        {
            return String.Format("{0}   {1:yyyy-MM-dd HH:mm:ss}   {2:N0} KB",
                Label, File.Modified.ToLocalTime(), Math.Ceiling(File.Size / 1024.0));
        }

        public static List<BackupSlotChoice> Read(SlotStore store, out bool complete)
        {
            var slots = store.Live().OrderByDescending(s => s.Modified)
                .ThenBy(s => s.Number).ThenBy(s => s.Name, StringComparer.Ordinal).ToList();
            complete = slots.Count > 0 && store.IsFullLiveList(slots);
            var choices = new List<BackupSlotChoice>(slots.Count);
            if (slots.Count == 0) return choices;

            // Compare the actual UTC timestamps, including fractions of a second.
            // A partial scan cannot establish which file was saved most recently.
            DateTime newest = slots[0].Modified;
            bool tied = slots.Count > 1 && slots[1].Modified == newest;
            foreach (SlotFile file in slots)
            {
                bool latest = complete && file.Modified == newest;
                choices.Add(new BackupSlotChoice(file, latest && !tied, latest && tied));
            }
            return choices;
        }
    }
}
