using System.Collections.Generic;
using Colossal;
using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;

namespace EconomyMakesSense
{
    [FileLocation("EconomyMakesSense")]
    public sealed class EconomyMakesSenseSettings : ModSetting
    {
        public const string kMainSection = "Main";

        public EconomyMakesSenseSettings(IMod mod) : base(mod)
        {
        }

        [SettingsUIHidden]
        public bool DialogOpen { get; set; }

        [SettingsUIHidden]
        public string ActiveTab { get; set; } = "prices";

        [SettingsUIHidden]
        public string ResourceFilter { get; set; } = "all";

        [SettingsUIHidden]
        public bool Realtime { get; set; }

        // Negative geometry means the dialog has not yet been moved or resized by the player.
        [SettingsUIHidden]
        public int DialogX { get; set; } = -1;

        [SettingsUIHidden]
        public int DialogY { get; set; } = -1;

        [SettingsUIHidden]
        public int DialogWidth { get; set; } = -1;

        [SettingsUIHidden]
        public int DialogHeight { get; set; } = -1;

        [SettingsUIHidden]
        public int PricesDialogX { get; set; } = -1;

        [SettingsUIHidden]
        public int PricesDialogY { get; set; } = -1;

        [SettingsUIHidden]
        public int PricesDialogWidth { get; set; } = -1;

        [SettingsUIHidden]
        public int PricesDialogHeight { get; set; } = -1;

        [SettingsUIHidden]
        public int ProductionDialogX { get; set; } = -1;

        [SettingsUIHidden]
        public int ProductionDialogY { get; set; } = -1;

        [SettingsUIHidden]
        public int ProductionDialogWidth { get; set; } = -1;

        [SettingsUIHidden]
        public int ProductionDialogHeight { get; set; } = -1;

        [SettingsUIHidden]
        public int StorageDialogX { get; set; } = -1;

        [SettingsUIHidden]
        public int StorageDialogY { get; set; } = -1;

        [SettingsUIHidden]
        public int StorageDialogWidth { get; set; } = -1;

        [SettingsUIHidden]
        public int StorageDialogHeight { get; set; } = -1;

        [SettingsUIHidden]
        public int TradeDialogX { get; set; } = -1;

        [SettingsUIHidden]
        public int TradeDialogY { get; set; } = -1;

        [SettingsUIHidden]
        public int TradeDialogWidth { get; set; } = -1;

        [SettingsUIHidden]
        public int TradeDialogHeight { get; set; } = -1;

        [SettingsUIHidden]
        public string TradePeriod { get; set; } = "average";

        [SettingsUISection(kMainSection)]
        [SettingsUISlider(min = 80, max = 200, step = 5)]
        public int DialogFontSize { get; set; } = 100;

        public override void SetDefaults()
        {
            DialogOpen = false;
            ActiveTab = "prices";
            ResourceFilter = "all";
            Realtime = false;
            DialogX = -1;
            DialogY = -1;
            DialogWidth = -1;
            DialogHeight = -1;
            PricesDialogX = -1;
            PricesDialogY = -1;
            PricesDialogWidth = -1;
            PricesDialogHeight = -1;
            ProductionDialogX = -1;
            ProductionDialogY = -1;
            ProductionDialogWidth = -1;
            ProductionDialogHeight = -1;
            StorageDialogX = -1;
            StorageDialogY = -1;
            StorageDialogWidth = -1;
            StorageDialogHeight = -1;
            TradeDialogX = -1;
            TradeDialogY = -1;
            TradeDialogWidth = -1;
            TradeDialogHeight = -1;
            TradePeriod = "average";
            DialogFontSize = 100;
        }
    }

    public sealed class LocaleEN : IDictionarySource
    {
        private readonly EconomyMakesSenseSettings m_Settings;

        public LocaleEN(EconomyMakesSenseSettings settings)
        {
            m_Settings = settings;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(
            IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                { m_Settings.GetSettingsLocaleID(), "Economy Makes Sense" },
                { m_Settings.GetOptionTabLocaleID(EconomyMakesSenseSettings.kMainSection), "Main" },
                { m_Settings.GetOptionLabelLocaleID(nameof(EconomyMakesSenseSettings.DialogFontSize)), "Dialog content font size (%)" },
                { m_Settings.GetOptionDescLocaleID(nameof(EconomyMakesSenseSettings.DialogFontSize)), "Text size inside the dialog. The dialog title is not affected." },
            };
        }

        public void Unload()
        {
        }
    }
}
