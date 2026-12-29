using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VanillaCombatOverhaul
{
    public class VCOMod : Mod
    {
        public static VCOSettings Settings { get; private set; }

        private Vector2 scrollPosition;
        private SettingsTab drawnTab = SettingsTab.Combat;

        /// <summary>Content height per tab, measured on the previous frame.</summary>
        private readonly Dictionary<SettingsTab, float> contentHeights =
            new Dictionary<SettingsTab, float>();

        /// <summary>Height assumed for a tab not yet measured; taller than any tab so nothing is clipped.</summary>
        private const float UnmeasuredHeight = 4000f;

        // Expanded section keys; sections start collapsed.
        private static readonly HashSet<string> ExpandedSections = new HashSet<string>();

        // Requirement key for the options being drawn, while their parent switch is off; null otherwise.
        private static string requirement;

        // Text drawn every frame, built on first draw and cleared when the settings window closes.
        private static List<TabRecord> tabs;
        private static readonly Dictionary<string, string> TranslatedText = new Dictionary<string, string>();
        private static readonly Dictionary<(string key, bool restart, string requirement), (string label, string tip)> ToggleText =
            new Dictionary<(string, bool, string), (string, string)>();
        private static readonly Dictionary<(string key, float value), string> SliderLabels = new Dictionary<(string, float), string>();
        private static readonly Dictionary<(string key, string requirement), string> SliderTips = new Dictionary<(string, string), string>();
        private static readonly Dictionary<FireMode, string> TuningHeadings = new Dictionary<FireMode, string>();

        public VCOMod(ModContentPack content) : base(content)
        {
            // Mod constructors run before def loading, so XML PatchOperations can read this.
            Settings = GetSettings<VCOSettings>();
        }

        public override string SettingsCategory() => "VCO_ModName".Translate();

        public override void WriteSettings()
        {
            base.WriteSettings();
            PatchOperationSettingGated.InvalidateSnapshot();
            ProjectileSpeedUtility.Apply(Settings.projectileSpeedScale);
            ClearTextCache();
        }

        private static void ClearTextCache()
        {
            tabs = null;
            TranslatedText.Clear();
            ToggleText.Clear();
            SliderLabels.Clear();
            SliderTips.Clear();
            TuningHeadings.Clear();
        }

        /// <summary>A keyed translation, looked up once while the settings window is open.</summary>
        private static string Translated(string key)
        {
            if (!TranslatedText.TryGetValue(key, out var text))
            {
                text = key.Translate();
                TranslatedText[key] = text;
            }
            return text;
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var s = Settings;

            var tabAnchor = new Rect(inRect.x, inRect.y + TabDrawer.TabHeight, inRect.width, 0f);
            var body = new Rect(inRect.x, inRect.y + TabDrawer.TabHeight, inRect.width,
                                inRect.height - TabDrawer.TabHeight);
            Widgets.DrawMenuSection(body);

            tabs ??= new List<TabRecord>
            {
                Tab("VCO_Tab_Combat", SettingsTab.Combat),
                Tab("VCO_Tab_Equipment", SettingsTab.Equipment)
            };
            TabDrawer.DrawTabs(tabAnchor, tabs);

            if (s.CurrentTab != drawnTab)
            {
                drawnTab = s.CurrentTab;
                scrollPosition = Vector2.zero;
            }

            var outRect = body.ContractedBy(12f);

            if (!contentHeights.TryGetValue(s.CurrentTab, out var contentHeight))
            {
                contentHeight = UnmeasuredHeight;
            }

            // Clamped before drawing so collapsing a section never shows blank space past the end.
            scrollPosition.y = Mathf.Clamp(scrollPosition.y, 0f,
                                           Mathf.Max(0f, contentHeight - outRect.height));

            var viewRect = new Rect(0f, 0f, outRect.width - 20f, Mathf.Max(contentHeight, outRect.height));

            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
            // One column: overflow would otherwise wrap off-screen and the measured height would never grow.
            var l = new Listing_Standard { maxOneColumn = true };
            l.Begin(viewRect);

            switch (s.CurrentTab)
            {
                case SettingsTab.Equipment:
                    DrawEquipment(l, s);
                    break;
                default:
                    DrawCombat(l, s);
                    break;
            }

            contentHeights[s.CurrentTab] = l.CurHeight + 8f;
            l.End();
            Widgets.EndScrollView();
        }

        private static TabRecord Tab(string key, SettingsTab tab) =>
            new TabRecord(key.Translate(), () => Settings.CurrentTab = tab, () => Settings.CurrentTab == tab);

        private static void DrawCombat(Listing_Standard l, VCOSettings s)
        {
            if (Section(l, "VCO_Section_Melee"))
            {
                Toggle(l, "VCO_Parry", ref s.enableParry);
                var previousParry = BeginDependent(s.enableParry, "VCO_RequiresParry");
                s.parryChanceScale = Slider(l, "VCO_ParryChanceScale", s.parryChanceScale, 0f, 2f, 0.05f, "0.00");
                s.parryAnimalScale = Slider(l, "VCO_ParryAnimalScale", s.parryAnimalScale, 0f, 1f, 0.05f, "0.00");
                requirement = previousParry;
                Toggle(l, "VCO_Counter", ref s.enableCounterAttack,
                       requirementKey: s.enableParry ? null : "VCO_RequiresParry");
                Toggle(l, "VCO_PointBlank", ref s.enablePointBlank);
            }

            if (Section(l, "VCO_Section_Armor"))
            {
                Toggle(l, "VCO_AdvancedArmor", ref s.enableAdvancedArmor);
                var previous = BeginDependent(s.enableAdvancedArmor, "VCO_RequiresAdvancedArmor");
                s.penetrationScale = Slider(l, "VCO_PenetrationScale", s.penetrationScale, 1f, 3f, 0.25f, "0.00");
                requirement = previous;
                Toggle(l, "VCO_ArmorDurability", ref s.enableArmorDurability);
            }

            if (Section(l, "VCO_Section_Damage"))
            {
                Toggle(l, "VCO_DirectionalDamage", ref s.enableDirectionalDamage, restartRequired: true);
                Toggle(l, "VCO_MeleeFlanking", ref s.enableMeleeFlanking,
                       requirementKey: s.enableDirectionalDamage ? null : "VCO_RequiresDirectionalDamage");
                Toggle(l, "VCO_HeightTargeting", ref s.enableHeightTargeting);
                Toggle(l, "VCO_KeepAimBetweenDrafts", ref s.keepAimBetweenDrafts,
                       requirementKey: s.enableHeightTargeting ? null : "VCO_RequiresHeightTargeting");
                Toggle(l, "VCO_DeathOnDowned", ref s.deathOnDowned);
            }

            if (Section(l, "VCO_Section_Wounds"))
            {
                var enabled = s.enableBulletWorker || s.enableArrowWorker;
                var before = enabled;
                Toggle(l, "VCO_ProjectileWounds", ref enabled);
                if (enabled != before)
                {
                    s.enableBulletWorker = enabled;
                    s.enableArrowWorker = enabled;
                }
            }

            if (Section(l, "VCO_Section_Ranged"))
            {
                Toggle(l, "VCO_AdvancedAccuracy", ref s.enableAdvancedAccuracy);
                Toggle(l, "VCO_Evasion", ref s.enableEvasion);
                Toggle(l, "VCO_FiringArc", ref s.enableFiringArc);
                Toggle(l, "VCO_MovedTargetMisses", ref s.enableMovedTargetMisses);
                s.projectileSpeedScale = Slider(l, "VCO_ProjectileSpeedScale", s.projectileSpeedScale, 0.5f, 2f, 0.05f, "0.00");
                Toggle(l, "VCO_VisibleTracers", ref s.enableVisibleTracers);
                var otherMod = RulesOfEngagementCompat.Active ? "VCO_HandledByRulesOfEngagement" : null;
                Toggle(l, "VCO_RunAndGun", ref s.enableRunAndGun, requirementKey: otherMod);
                Toggle(l, "VCO_RunAndGunNpcs", ref s.runAndGunForNpcs,
                       requirementKey: otherMod ?? (s.enableRunAndGun ? null : "VCO_RequiresRunAndGun"));
            }

            if (Section(l, "VCO_Section_Suppression"))
            {
                Toggle(l, "VCO_Suppression", ref s.enableSuppression);
                var previous = BeginDependent(s.enableSuppression, "VCO_RequiresSuppression");
                Toggle(l, "VCO_SuppressionPinning", ref s.enableSuppressionPinning);
                Toggle(l, "VCO_SuppressionMood", ref s.enableSuppressionMood);
                s.suppressionStrength = Slider(l, "VCO_SuppressionStrength", s.suppressionStrength,
                                               0.25f, 3f, 0.05f, "0.00");
                requirement = previous;
            }

            if (Section(l, "VCO_Section_FireModes"))
            {
                Toggle(l, "VCO_FireModes", ref s.enableFireModes);
                var previous = BeginDependent(s.enableFireModes, "VCO_RequiresFireModes");
                DrawFireModes(l, s);
                requirement = previous;
            }
        }

        private static void DrawFireModes(Listing_Standard l, VCOSettings s)
        {
            Toggle(l, "VCO_FireModesNpc", ref s.fireModesForNpcs);

            l.Gap(6f);
            s.fireModeShortBurstRange = Slider(l, "VCO_FireModeShortBurstRange",
                                               s.fireModeShortBurstRange, 1f, 40f, 1f, "0");
            s.fireModePrecisionRange = Slider(l, "VCO_FireModePrecisionRange",
                                              s.fireModePrecisionRange, 1f, 60f, 1f, "0");
            // Precision starts where Short Burst does at the earliest, never before it.
            s.fireModePrecisionRange = Mathf.Max(s.fireModePrecisionRange, s.fireModeShortBurstRange);

            DrawTuning(l, FireMode.Precision, s.precisionTuning);
            DrawTuning(l, FireMode.ShortBurst, s.shortBurstTuning);
            DrawTuning(l, FireMode.Suppression, s.suppressionTuning);

            l.Gap(6f);
            var wasEnabled = GUI.enabled;
            GUI.enabled = requirement == null;
            if (l.ButtonText(Translated("VCO_FireModeReset")) && requirement == null)
            {
                s.ResetFireModes();
            }
            GUI.enabled = wasEnabled;
        }

        private static void DrawTuning(Listing_Standard l, FireMode mode, FireModeTuning t)
        {
            l.Gap(8f);
            if (!TuningHeadings.TryGetValue(mode, out var heading))
            {
                heading = FireModeUtility.LabelFor(mode).Colorize(ColoredText.SubtleGrayColor);
                TuningHeadings[mode] = heading;
            }
            l.Label(heading);
            t.accuracy = Slider(l, "VCO_FireModeAccuracy", t.accuracy, 0.25f, 3f, 0.05f, "0.00");
            t.aimTime = Slider(l, "VCO_FireModeAimTime", t.aimTime, 0.25f, 3f, 0.05f, "0.00");
            t.cooldown = Slider(l, "VCO_FireModeCooldown", t.cooldown, 0.25f, 3f, 0.05f, "0.00");
            t.burstFactor = Slider(l, "VCO_FireModeBurst", t.burstFactor, 0.25f, 4f, 0.05f, "0.00");
            t.burstMaxChange = Mathf.RoundToInt(
                Slider(l, "VCO_FireModeBurstLimit", t.burstMaxChange, 0f, 30f, 1f, "0"));
        }

        private static void DrawEquipment(Listing_Standard l, VCOSettings s)
        {
            if (Section(l, "VCO_Section_AutoEquip"))
            {
                l.Label(Translated("VCO_AutoEquip_Intro"));
                l.Gap(6f);
                Toggle(l, "VCO_AutoEquip", ref s.enableAutoEquip, restartRequired: true,
                       requirementKey: RulesOfEngagementCompat.Active ? "VCO_HandledByRulesOfEngagement" : null);
                if (RulesOfEngagementCompat.Active)
                {
                    Toggle(l, "VCO_AutoPrimaryRulesOfEngagement", ref s.enableAutoPrimary);
                }
                else
                {
                    Toggle(l, "VCO_AutoPrimary", ref s.enableAutoPrimary,
                           requirementKey: s.enableAutoEquip ? null : "VCO_RequiresLoadouts");
                }
            }

            if (Section(l, "VCO_Section_Apparel"))
            {
                var enabled = s.enableHandFeetPatch || s.enableAcidHeatPatch || s.enableThumpBluntPatch
                              || s.enableGlassesHelmetPatch || s.enableNoseMouthPatch
                              || s.enableMaskPatch || s.enableHeadsetPatch
                              || s.enableArrayHeadsetPatch || s.enableApparelTweaks;
                var before = enabled;
                Toggle(l, "VCO_ApparelCoverage", ref enabled, restartRequired: true);
                if (enabled != before)
                {
                    s.enableHandFeetPatch = enabled;
                    s.enableAcidHeatPatch = enabled;
                    s.enableThumpBluntPatch = enabled;
                    s.enableGlassesHelmetPatch = enabled;
                    s.enableNoseMouthPatch = enabled;
                    s.enableMaskPatch = enabled;
                    s.enableHeadsetPatch = enabled;
                    s.enableArrayHeadsetPatch = enabled;
                    s.enableApparelTweaks = enabled;
                }
            }
        }

        /// <summary>Clickable foldout heading; returns true while the section is expanded.</summary>
        private static bool Section(Listing_Standard l, string key)
        {
            l.Gap(8f);
            var rect = l.GetRect(28f);
            var expanded = ExpandedSections.Contains(key);

            Widgets.DrawHighlightIfMouseover(rect);
            if (Widgets.ButtonInvisible(rect))
            {
                if (expanded)
                {
                    ExpandedSections.Remove(key);
                }
                else
                {
                    ExpandedSections.Add(key);
                }
                expanded = !expanded;
            }

            var icon = expanded ? TexButton.Collapse : TexButton.Reveal;
            GUI.DrawTexture(new Rect(rect.x, rect.y + 2f, 24f, 24f), icon);

            var previous = Text.Font;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(rect.x + 28f, rect.y, rect.width - 28f, rect.height), Translated(key));
            Text.Font = previous;

            l.GapLine(4f);
            return expanded;
        }

        /// <summary>A labeled checkbox with the key plus "_Tip" as its tooltip.</summary>
        private static void Toggle(Listing_Standard l, string key, ref bool value,
                                   bool restartRequired = false, string requirementKey = null)
        {
            requirementKey ??= requirement;
            if (!ToggleText.TryGetValue((key, restartRequired, requirementKey), out var text))
            {
                var label = key.Translate().ToString();
                var tip = (key + "_Tip").Translate().ToString();
                if (restartRequired)
                {
                    label += "  " + "VCO_RestartTag".Translate();
                    tip += "\n\n" + "VCO_RestartTag_Tip".Translate();
                }
                if (requirementKey != null)
                {
                    tip += "\n\n" + requirementKey.Translate();
                }
                text = (label, tip);
                ToggleText[(key, restartRequired, requirementKey)] = text;
            }

            var wasEnabled = GUI.enabled;
            if (requirementKey != null)
            {
                GUI.enabled = false;
            }
            var before = value;
            l.CheckboxLabeled(text.label, ref value, text.tip);
            GUI.enabled = wasEnabled;
            if (requirementKey != null)
            {
                value = before;
            }
            if (restartRequired && before != value)
            {
                Messages.Message("VCO_RestartNeeded".Translate(), MessageTypeDefOf.CautionInput, false);
            }
        }

        /// <summary>Snapped to step; the label takes the value as {0}. Inert while a requirement is set.</summary>
        private static float Slider(Listing_Standard l, string key, float value, float min, float max,
                                    float step, string format)
        {
            if (!SliderLabels.TryGetValue((key, value), out var label))
            {
                label = key.Translate(value.ToString(format)).ToString();
                SliderLabels[(key, value)] = label;
            }
            if (!SliderTips.TryGetValue((key, requirement), out var tip))
            {
                tip = (key + "_Tip").Translate().ToString();
                if (requirement != null)
                {
                    tip += "\n\n" + requirement.Translate();
                }
                SliderTips[(key, requirement)] = tip;
            }
            var wasEnabled = GUI.enabled;
            if (requirement != null)
            {
                GUI.enabled = false;
            }
            var result = l.SliderLabeled(label, value, min, max, 0.6f, tip);
            GUI.enabled = wasEnabled;
            return requirement != null ? value : Mathf.Clamp(GenMath.RoundTo(result, step), min, max);
        }

        /// <summary>Grays out the options that follow while their switch is off; returns the requirement to restore after them.</summary>
        private static string BeginDependent(bool available, string requirementKey)
        {
            var previous = requirement;
            requirement = available ? previous : requirementKey;
            return previous;
        }

    }
}
