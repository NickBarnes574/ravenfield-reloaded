// UX-V01b-1 (Nick 14 Dec, D5): the shared list browser (EquipmentList) shows any kind of item through a source.
// The source supplies what used to be weapon-specific in EquipmentList: art, the impact line, the comparison line,
// the sorts it cycles, the "current" text and the wording. WeaponSource reproduces the accepted UX-04c behavior
// exactly (same calls, same strings); VehicleSource is the vehicle browser.
using System.Collections.Generic;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    // Every user-visible word EquipmentList draws itself (weapon defaults = the accepted UX-04c strings).
    internal class BrowserWords
    {
        public string SearchPrompt = "Search equipment", AllCaption = "ALL EQUIPMENT", TagsCaption = "GAME TAGS", AllTagsLabel = "All tags";
        public string FocusCaption = "FOCUSED ITEM", CurrentCaption = "CURRENTLY EQUIPPED", ImpactCaption = "Slot impact", CurrentWord = "Equipped";
        public string NoneTitle = "No item selected", NoneMatch = "No equipment matches these filters";
        public string HiddenCurrent = "The equipped item is hidden by the filters.  Clear filters";
        public string RecentHint = "Equipment you equip shows up here.";
        public string Noun = "item";
        public int MetaTags = 0;   // details subtitle: how many tags after the source (0 = all)
        public bool ArtFill = false;   // details picture takes all spare height (vehicles, 0.85.0.104 Nick: picture first)
        public string[] FactKeys = null;   // details fact rows shown (null = all)
        public string HiddenRule = "hidden by team rules", ShownRule = "not allowed (shown dimmed)";   // subtitle words for restricted items
    }

    internal interface IBrowserSource
    {
        BrowserWords Words { get; }
        EquipSort[] Sorts { get; }                     // null = the weapon cycle
        EquipSort Sort { get; set; }                   // kept for the session, per source
        Sprite Art(EquipItem it);                      // row picture (null = Thumbnail backing only)
        Sprite DetailArt(EquipItem it);                // details picture
        string Impact(EquipItem it);                   // "" = no impact line
        string Compare(EquipItem it, EquipItem current, HashSet<string> typeTags);
        string CurrentText(IList<EquipItem> items, EquipItem current);   // the CURRENTLY ... line
    }

    internal sealed class WeaponSource : IBrowserSource
    {
        public static readonly WeaponSource Instance = new WeaponSource();
        static readonly BrowserWords words = new BrowserWords();
        static EquipSort sort = EquipSort.Default;
        public BrowserWords Words => words;
        public EquipSort[] Sorts => null;
        public EquipSort Sort { get => sort; set => sort = value; }
        public Sprite Art(EquipItem it) => it.Nothing ? WeaponPicker.NothingSprite : WeaponPicker.SpriteOf(it.Ref as Entry);
        public Sprite DetailArt(EquipItem it) => Art(it);
        public string Impact(EquipItem it) => WeaponPicker.EffectLine(it.Ref as Entry);
        public string Compare(EquipItem it, EquipItem current, HashSet<string> typeTags) => EquipmentQuery.Compare(it, current, typeTags);
        public string CurrentText(IList<EquipItem> items, EquipItem current) => current == null || current.Nothing ? "Nothing" : current.Name;
    }
}
