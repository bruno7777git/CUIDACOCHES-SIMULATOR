using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Jobs;

namespace Cuidacoches.Tests.EditMode.Review
{
    public class ReviewLocalizationKeysTests
    {
        [Test]
        public void StreetJobCatalog_AndPhoneMessageKeys_ExistInSpanishAndEnglish()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection("UI_Strings");
            Assert.IsNotNull(collection, "Missing UI_Strings collection");
            var es = collection.GetTable(new LocaleIdentifier("es")) as StringTable;
            var en = collection.GetTable(new LocaleIdentifier("en")) as StringTable;
            Assert.IsNotNull(es, "Missing UI_Strings es table");
            Assert.IsNotNull(en, "Missing UI_Strings en table");

            var keys = new HashSet<string>();
            foreach (var job in StreetJobCatalog.CreateDefaultCatalog())
            {
                if (!string.IsNullOrEmpty(job.MessageKey)) keys.Add(job.MessageKey);
            }
            keys.Add(StreetJobBoard.JobCompletedMessageKey);
            keys.Add(CorruptCopTipoffLogic.TipoffMessageKey);
            keys.Add("msg_friend_police_warning");

            foreach (var key in keys)
            {
                Assert.IsNotNull(es.GetEntry(key), $"Missing es UI_Strings.{key}");
                Assert.IsNotNull(en.GetEntry(key), $"Missing en UI_Strings.{key}");
            }
        }

        [Test]
        public void ReviewUiLocalizationKeys_ExistInSpanishAndEnglish()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection("UI_Strings");
            Assert.IsNotNull(collection, "Missing UI_Strings collection");
            var es = collection.GetTable(new LocaleIdentifier("es")) as StringTable;
            var en = collection.GetTable(new LocaleIdentifier("en")) as StringTable;
            Assert.IsNotNull(es, "Missing UI_Strings es table");
            Assert.IsNotNull(en, "Missing UI_Strings en table");

            string[] keys =
            {
                "phone_back_home", "phone_day", "phone_app_map_title", "phone_app_profile_title",
                "phone_app_crew_title", "phone_app_jobs_title", "phone_app_settings_title",
                "phone_level_points", "phone_icon_map", "phone_icon_profile", "phone_jobs_card",
                "phone_home_hint", "phone_jobs_no_signal", "phone_jobs_trust_title",
                "trust_tier_unknown", "trust_tier_known", "trust_tier_trusted", "trust_tier_inner_circle",
                "phone_jobs_empty", "phone_job_status_done", "phone_job_status_expired",
                "phone_job_status_blocks", "phone_job_progress", "job_objective_park_cars",
                "job_objective_clean_windshields", "job_objective_scratch_cars", "job_objective_loot_cars",
                "job_objective_sell_items", "job_objective_resolve_bribe", "job_objective_remove_clamp",
                "phone_skills_points", "skills_branch_laburo", "skills_branch_calle", "skills_branch_superv",
                "phone_skill_req", "phone_skill_active", "phone_skill_unlock_short", "phone_skill_locked",
                "phone_stats_level", "phone_stats_xp", "phone_stat_cash", "phone_stat_stash",
                "phone_stat_zones", "phone_stat_friends", "phone_stat_stars", "phone_stat_clean",
                "phone_worker_status", "crew_state_defending", "crew_state_idle", "phone_worker_no_other_zone",
                "phone_worker_move_to", "phone_language_button", "phone_language_feedback_es",
                "phone_language_feedback_en", "phone_save_button", "phone_save_ok", "phone_save_fail",
                "phone_stats_carpa",
                "inventory_close", "inventory_bag_title", "inventory_stash_header", "inventory_scroll_more",
                "inventory_select_slot", "inventory_slot_origin", "inventory_equip", "inventory_item_meta",
                "inventory_state_stolen", "inventory_state_equipped", "inventory_state_legal",
                "item_category_consumable", "item_category_weapon", "item_category_mask",
                "item_category_lockpick", "item_category_loot", "item_category_gear", "item_category_misc",
                "inventory_mask_label", "inventory_lockpick_label",
                "lockpick_title", "lockpick_pin", "lockpick_attempts", "lockpick_controls",
                "blackjack_insufficient_funds", "blackjack_invalid_bet", "blackjack_pick_chip",
                "blackjack_balance", "blackjack_bet_prompt", "blackjack_outcome_blackjack",
                "blackjack_outcome_win", "blackjack_outcome_push", "blackjack_outcome_bust",
                "blackjack_outcome_lose", "blackjack_payout", "blackjack_selected_bet", "blackjack_title",
                "blackjack_rules", "blackjack_dealer", "blackjack_player", "blackjack_all_in",
                "blackjack_hit", "blackjack_stand", "blackjack_double", "blackjack_exit", "blackjack_shoe",
                "slots_insufficient_funds", "slots_invalid_bet", "slots_spinning", "slots_bet",
                "slots_jackpot", "slots_win", "slots_lose", "slots_pick_bet", "slots_balance",
                "slots_symbol_limon", "slots_symbol_birra", "slots_symbol_pucho", "slots_symbol_auto",
                "slots_symbol_llave", "slots_symbol_billete", "slots_symbol_777", "slots_title",
                "slots_jackpot_pill", "slots_paytable", "slots_spin_button", "slots_exit",
                "godmode_entry", "godmode_title", "godmode_on", "godmode_off", "godmode_time",
                "time_morning", "time_afternoon", "time_night", "godmode_weather", "godmode_events",
                "godmode_give_all", "godmode_level_max", "godmode_conquer_zones",
                "minimap_streets", "parking_centered", "parking_behind", "parking_ahead", "parking_adjust",
                "parking_metrics", "parking_controls", "shop_feedback_cannot_buy", "shop_sell_row_price",
                "zone_cuadra_1",
                "toast_parking_refused_pay", "toast_tip_mod_vest", "toast_tip_mod_skill",
                "toast_tip_mod_event", "toast_tip_mod_double_park"
            };

            foreach (var key in keys)
            {
                Assert.IsNotNull(es.GetEntry(key), $"Missing es UI_Strings.{key}");
                Assert.IsNotNull(en.GetEntry(key), $"Missing en UI_Strings.{key}");
            }
        }
    }
}
