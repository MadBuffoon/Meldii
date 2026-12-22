using Meldii;
using Xunit;

namespace Meldii.Tests
{
    public class MelderDestinationTests
    {
        private static readonly string[] Blacklist = new[]
        {
            "\\bin\\",
            "\\gui\\UISets\\",
            "\\gui\\components\\LoginUI\\"
        };

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("gui/components/MainUI/Addons")]
        [InlineData("gui\\components\\MainUI\\Addons")]
        [InlineData("GUI/Components/MainUI/Addons")]
        [InlineData("/gui/components/MainUI/Addons/")]
        [InlineData("Addons Folder (Documents\\Firefall\\Addons)")]
        [InlineData("Addons Folder (%USERPROFILE%\\Documents\\Firefall\\Addons)")]
        [InlineData("%USERPROFILE%\\Documents\\Firefall\\Addons")]
        [InlineData("%USERPROFILE%/Documents/Firefall/Addons")]
        public void FormatDestinationForDisplay_maps_addons_folder_choices(string rawDest)
        {
            Assert.Equal(MelderInfoDocument.AddonsFolderLabel, MelderInfoDocument.FormatDestinationForDisplay(rawDest));
        }

        [Fact]
        public void FormatDestinationForDisplay_keeps_core_ui_paths()
        {
            Assert.Equal("gui/components/MainUI/Panels/R5Chat", MelderInfoDocument.FormatDestinationForDisplay("gui/components/MainUI/Panels/R5Chat"));
            Assert.Equal("gui/components/MainUI/HUD/Squad", MelderInfoDocument.FormatDestinationForDisplay("  gui/components/MainUI/HUD/Squad  "));
            Assert.Equal("gui/lib", MelderInfoDocument.FormatDestinationForDisplay("gui/lib"));
            Assert.Equal("gui/skins", MelderInfoDocument.FormatDestinationForDisplay("gui/skins"));
            Assert.Equal("gui", MelderInfoDocument.FormatDestinationForDisplay("gui"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("gui/components/MainUI/Addons")]
        [InlineData("gui\\components\\MainUI\\Addons")]
        [InlineData("Addons Folder (Documents\\Firefall\\Addons)")]
        [InlineData("Addons Folder (%USERPROFILE%\\Documents\\Firefall\\Addons)")]
        [InlineData("%USERPROFILE%\\Documents\\Firefall\\Addons")]
        [InlineData("%USERPROFILE%/Documents/Firefall/Addons")]
        public void NormalizeDestinationForSave_writes_legacy_addons_path(string uiText)
        {
            Assert.Equal(MelderInfoDocument.DefaultDest, MelderInfoDocument.NormalizeDestinationForSave(uiText));
        }

        [Fact]
        public void NormalizeDestinationForSave_normalizes_core_ui_paths()
        {
            Assert.Equal("gui/components/MainUI/Panels/R5Chat", MelderInfoDocument.NormalizeDestinationForSave("gui\\components\\MainUI\\Panels\\R5Chat"));
            Assert.Equal("gui/components/MainUI/HUD", MelderInfoDocument.NormalizeDestinationForSave("/gui/components/MainUI/HUD/"));
            Assert.Equal("gui/lib", MelderInfoDocument.NormalizeDestinationForSave("gui/lib"));
            Assert.Equal("gui/skins", MelderInfoDocument.NormalizeDestinationForSave("gui/skins"));
            Assert.Equal("gui/components/MainUI/HUD/ActionBar", MelderInfoDocument.NormalizeDestinationForSave("gui/components/MainUI/HUD/ActionBar"));
            Assert.Equal("gui/components/MainUI/Panels/Inventory", MelderInfoDocument.NormalizeDestinationForSave(" gui/components/MainUI/Panels/Inventory "));
            Assert.Equal("gui", MelderInfoDocument.NormalizeDestinationForSave("gui"));
        }

        [Fact]
        public void Addons_folder_display_and_save_round_trip()
        {
            string display = MelderInfoDocument.FormatDestinationForDisplay(MelderInfoDocument.DefaultDest);
            Assert.Equal(MelderInfoDocument.AddonsFolderLabel, display);
            Assert.Equal(MelderInfoDocument.DefaultDest, MelderInfoDocument.NormalizeDestinationForSave(display));
        }

        [Theory]
        [InlineData("gui/components/MainUI/Addons", MelderInfoDocument.AddonsFolderLabel)]
        [InlineData("", MelderInfoDocument.AddonsFolderLabel)]
        [InlineData("gui/components/MainUI/Panels/R5Chat", "gui/components/MainUI/Panels/R5Chat")]
        [InlineData("gui\\components\\MainUI\\HUD\\Squad", "gui/components/MainUI/HUD/Squad")]
        [InlineData("gui/components/MainUI/HUD/ActionBar", "gui/components/MainUI/HUD/ActionBar")]
        [InlineData("gui/lib", "gui/lib")]
        [InlineData("gui/skins", "gui/skins")]
        [InlineData("gui", "gui")]
        [InlineData("%USERPROFILE%\\Documents\\Firefall\\Addons", MelderInfoDocument.AddonsFolderLabel)]
        [InlineData("Addons Folder (Documents\\Firefall\\Addons)", MelderInfoDocument.AddonsFolderLabel)]
        public void FindPresetDestination_matches_known_choices(string rawDest, string expectedPreset)
        {
            Assert.Equal(expectedPreset, MelderInfoDocument.FindPresetDestination(rawDest));
        }

        [Fact]
        public void FindPresetDestination_returns_null_for_custom_paths()
        {
            Assert.Null(MelderInfoDocument.FindPresetDestination("gui/components/MainUI/Panels/Inventory"));
            Assert.Null(MelderInfoDocument.FindPresetDestination("gui/components/MainUI/HUD/Chat"));
        }

        [Fact]
        public void CommonDestinations_lists_addons_folder_then_core_ui_presets()
        {
            Assert.Equal(MelderInfoDocument.AddonsFolderLabel, MelderInfoDocument.CommonDestinations[0]);
            Assert.Equal("gui", MelderInfoDocument.CommonDestinations[1]);
            Assert.Contains("gui", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI/Panels/R5Chat", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI/HUD/Squad", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI/HUD/ActionBar", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI/HUD", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI/Panels", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/lib", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/skins", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI/HUD/Reticle", MelderInfoDocument.CommonDestinations);
            Assert.Contains("gui/components/MainUI/Panels/Market", MelderInfoDocument.CommonDestinations);
            Assert.DoesNotContain("gui/components/MainUI/Addons", MelderInfoDocument.CommonDestinations);
        }

        [Fact]
        public void DescribeInstallTarget_previews_addons_folder()
        {
            DestinationInstallPreview preview = MelderInfoDocument.DescribeInstallTarget(
                MelderInfoDocument.AddonsFolderLabel,
                @"C:\Users\Pilot\Documents\Firefall\Addons",
                @"C:\Firefall",
                Blacklist);

            Assert.True(preview.IsAddonsFolder);
            Assert.False(preview.IsCoreUiMod);
            Assert.False(preview.IsBlacklisted);
            Assert.Equal(@"C:\Users\Pilot\Documents\Firefall\Addons", preview.ResolvedFullPath);
            Assert.Contains(@"C:\Users\Pilot\Documents\Firefall\Addons", preview.Summary);
            Assert.Contains("Addons Folder", preview.Summary);
            Assert.Contains("gui/components/MainUI/Addons", preview.Summary);
        }

        [Fact]
        public void DescribeInstallTarget_treats_legacy_addons_path_as_addons_folder()
        {
            DestinationInstallPreview preview = MelderInfoDocument.DescribeInstallTarget(
                "gui/components/MainUI/Addons",
                @"D:\Docs\Firefall\Addons",
                @"C:\ARES35-Test",
                Blacklist);

            Assert.True(preview.IsAddonsFolder);
            Assert.Equal(@"D:\Docs\Firefall\Addons", preview.ResolvedFullPath);
        }

        [Theory]
        [InlineData("%USERPROFILE%\\Documents\\Firefall\\Addons")]
        [InlineData("Addons Folder (Documents\\Firefall\\Addons)")]
        public void DescribeInstallTarget_recognizes_addons_folder_aliases(string uiText)
        {
            DestinationInstallPreview preview = MelderInfoDocument.DescribeInstallTarget(
                uiText,
                @"C:\Users\Pilot\Documents\Firefall\Addons",
                @"C:\Firefall",
                Blacklist);

            Assert.True(preview.IsAddonsFolder);
            Assert.False(preview.IsCoreUiMod);
            Assert.Equal(@"C:\Users\Pilot\Documents\Firefall\Addons", preview.ResolvedFullPath);
        }

        [Fact]
        public void AddonsFolderLabel_includes_userprofile_documents_path()
        {
            Assert.Equal("Addons Folder (%USERPROFILE%\\Documents\\Firefall\\Addons)", MelderInfoDocument.AddonsFolderLabel);
            Assert.True(MelderInfoDocument.IsAddonsFolderDestination("%USERPROFILE%\\Documents\\Firefall\\Addons"));
            Assert.True(MelderInfoDocument.IsAddonsFolderDestination("Addons Folder (Documents\\Firefall\\Addons)"));
            Assert.True(MelderInfoDocument.IsAddonsFolderDestination(MelderInfoDocument.AddonsFolderLabel));
        }

        [Theory]
        [InlineData("gui/components/MainUI/Panels/R5Chat", @"C:\Firefall\system\gui\components\MainUI\Panels\R5Chat")]
        [InlineData("gui/components/MainUI/HUD", @"C:\Firefall\system\gui\components\MainUI\HUD")]
        [InlineData("gui/components/MainUI/HUD/Squad", @"C:\Firefall\system\gui\components\MainUI\HUD\Squad")]
        [InlineData("gui", @"C:\Firefall\system\gui")]
        [InlineData("gui/lib", @"C:\Firefall\system\gui\lib")]
        [InlineData("gui/skins", @"C:\Firefall\system\gui\skins")]
        public void DescribeInstallTarget_previews_core_ui_game_folder_paths(string uiText, string expectedPath)
        {
            DestinationInstallPreview preview = MelderInfoDocument.DescribeInstallTarget(
                uiText,
                @"C:\Users\Pilot\Documents\Firefall\Addons",
                @"C:\Firefall",
                Blacklist);

            Assert.False(preview.IsAddonsFolder);
            Assert.True(preview.IsCoreUiMod);
            Assert.False(preview.IsBlacklisted);
            Assert.Equal(expectedPath, preview.ResolvedFullPath);
            Assert.Contains(expectedPath, preview.Summary);
            Assert.Contains("Core UI / Game Folder Mod", preview.Summary);
        }

        [Fact]
        public void DescribeInstallTarget_falls_back_when_firefall_path_is_missing()
        {
            DestinationInstallPreview preview = MelderInfoDocument.DescribeInstallTarget(
                "gui/lib",
                @"C:\Users\Pilot\Documents\Firefall\Addons",
                "",
                Blacklist);

            Assert.Equal(@"<Firefall folder>\system\gui\lib", preview.ResolvedFullPath);
            Assert.Contains(@"<Firefall folder>\system\gui\lib", preview.Summary);
        }

        [Theory]
        [InlineData("bin")]
        [InlineData("gui/UISets")]
        [InlineData("gui\\UISets\\Default")]
        [InlineData("gui/components/LoginUI")]
        [InlineData("gui/components/LoginUI/Login")]
        public void DescribeInstallTarget_detects_blacklisted_paths(string uiText)
        {
            DestinationInstallPreview preview = MelderInfoDocument.DescribeInstallTarget(
                uiText,
                @"C:\Users\Pilot\Documents\Firefall\Addons",
                @"C:\Firefall",
                Blacklist);

            Assert.True(preview.IsBlacklisted);
            Assert.Contains("Blocked path", preview.Summary);
            Assert.Contains("\\bin\\", preview.Summary);
            Assert.Contains("\\gui\\UISets\\", preview.Summary);
            Assert.Contains("\\gui\\components\\LoginUI\\", preview.Summary);
        }

        [Fact]
        public void DescribeInstallTarget_allows_normal_core_ui_paths()
        {
            DestinationInstallPreview preview = MelderInfoDocument.DescribeInstallTarget(
                "gui/components/MainUI/Panels/R5Chat",
                @"C:\Users\Pilot\Documents\Firefall\Addons",
                @"C:\Firefall",
                Blacklist);

            Assert.False(preview.IsBlacklisted);
        }
    }
}
