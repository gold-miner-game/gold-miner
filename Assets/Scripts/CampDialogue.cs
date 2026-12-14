using System.Collections.Generic;

// Speaker and visitor use ChampionSpawner's roster order:
// Hyde, Rolling, Scrat, Rero Rero, Elsa, Hulk.
// References inform personality and speech only. Subjects belong to this camp;
// do not import a reference character's occupation, hobbies, history, or catchphrases.
public static class CampDialogue
{
    const int RosterSize = 6;
    static Dictionary<int, string[]> Conversations { get { if (ConversationsLocalizedRevision != Loc.Revision) { ConversationsLocalizedRevision = Loc.Revision; ConversationsLocalized = null; } if (ConversationsLocalized == null) ConversationsLocalized = new Dictionary<int, string[]>
    {
        // Hyde / Shirou Emiya: earnest help and self-neglect, with ordinary tastes and hopes of his own.
        { 0 * RosterSize + 1, new[] {
            Loc.T("camp.i_found_the_blanket_you_left_by"),
            Loc.T("camp.you_said_you_had_a_spare_but"),
            Loc.T("camp.i_ll_bring_it_back_before_dark") } },
        { 0 * RosterSize + 2, new[] {
            Loc.T("camp.i_tried_making_bread_with_acorn_flour"),
            Loc.T("camp.don_t_look_like_that_i_used"),
            Loc.T("camp.here_taste_it_if_it_s_bad") } },
        { 0 * RosterSize + 3, new[] {
            Loc.T("camp.rain_upstairs_i_think_the_water_coming"),
            Loc.T("camp.i_used_to_leave_the_window_open"),
            Loc.T("camp.if_we_find_a_way_out_i") } },
        { 0 * RosterSize + 4, new[] {
            Loc.T("camp.one_of_the_miners_left_his_lunch"),
            Loc.T("camp.i_kept_thinking_someone_must_have_packed"),
            Loc.T("camp.i_know_he_was_trying_to_catch") } },
        { 0 * RosterSize + 5, new[] {
            Loc.T("camp.you_asked_what_i_d_do_if"),
            Loc.T("camp.i_d_like_to_walk_somewhere_without"),
            Loc.T("camp.that_probably_sounds_small_it_sounds_good") } },
        // Rolling / Eriri Sawamura: proud, competitive, sensitive to criticism; care is easier to give than admit.
        { 1 * RosterSize + 0, new[] {
            Loc.T("camp.you_ve_got_mud_behind_your_ear"),
            Loc.T("camp.stop_rubbing_it_you_re_spreading_it"),
            Loc.T("camp.there_honestly_does_nobody_check_you_before") } },
        { 1 * RosterSize + 2, new[] {
            Loc.T("camp.rain_again_i_can_tell_because_you"),
            Loc.T("camp.there_s_a_dry_cushion_behind_me"),
            Loc.T("camp.the_acorn_gets_a_cushion_too_fine") } },
        { 1 * RosterSize + 3, new[] {
            Loc.T("camp.i_heard_a_hook_outside_last_night"),
            Loc.T("camp.i_d_already_packed_everything_even_the"),
            Loc.T("camp.don_t_tell_the_others_i_want") } },
        { 1 * RosterSize + 4, new[] {
            Loc.T("camp.everyone_liked_your_idea_for_dinner_i"),
            Loc.T("camp.no_i_m_glad_we_re_doing"),
            Loc.T("camp.save_me_the_seat_beside_you_i") } },
        { 1 * RosterSize + 5, new[] {
            Loc.T("camp.move_your_foot_my_yarn_rolled_under"),
            Loc.T("camp.don_t_kick_it_i_ll_end"),
            Loc.T("camp.roll_it_back_slower_this_time_and") } },
        // Scrat / Ice Age: wordless acorn obsession and physical comedy, plus hunger, sleep, shelter, and fleeting connection.
        { 2 * RosterSize + 0, new[] {
            Loc.T("camp.sniffs_an_empty_hole_points_at_your"),
            Loc.T("camp.follows_you_to_another_hole_his_buried"),
            Loc.T("camp.delighted_he_leads_you_to_a_clearing") } },
        { 2 * RosterSize + 1, new[] {
            Loc.T("camp.pulls_a_length_of_yarn_toward_his"),
            Loc.T("camp.tugs_you_hold_firm_he_puts_down"),
            Loc.T("camp.you_release_the_yarn_he_grabs_both") } },
        { 2 * RosterSize + 3, new[] {
            Loc.T("camp.a_ceiling_drip_lands_on_his_acorn"),
            Loc.T("camp.looks_up_offended_holds_a_leaf_over"),
            Loc.T("camp.you_offer_a_larger_leaf_he_crawls") } },
        { 2 * RosterSize + 4, new[] {
            Loc.T("camp.asleep_against_his_stump_he_runs_in"),
            Loc.T("camp.wakes_with_a_squeak_checks_his_acorn"),
            Loc.T("camp.settles_beside_your_scarf_one_paw_stays") } },
        { 2 * RosterSize + 5, new[] {
            Loc.T("camp.finds_a_washer_from_a_miner_s"),
            Loc.T("camp.threads_it_over_his_acorn_it_fits"),
            Loc.T("camp.tries_to_take_it_off_pulls_harder") } },
        // Rero / Utena + Touga: protective idealism, cultivated charm, and mixed motives; no borrowed prince identity.
        { 3 * RosterSize + 0, new[] {
            Loc.T("camp.i_ve_been_trying_to_eat_politely"),
            Loc.T("camp.then_a_fly_crossed_the_table_i"),
            Loc.T("camp.your_bowl_survived_i_hope_that_counts") } },
        { 3 * RosterSize + 1, new[] {
            Loc.T("camp.you_don_t_have_to_announce_a"),
            Loc.T("camp.you_may_simply_like_it_here_i"),
            Loc.T("camp.the_flat_stone_stays_warm_longest_i") } },
        { 3 * RosterSize + 2, new[] {
            Loc.T("camp.i_used_to_fold_leaves_into_little"),
            Loc.T("camp.this_one_has_survived_two_laps_of"),
            Loc.T("camp.you_may_ride_along_but_your_acorn") } },
        { 3 * RosterSize + 4, new[] {
            Loc.T("camp.someone_has_been_leaving_little_stones_along"),
            Loc.T("camp.i_was_going_to_offer_to_guide"),
            Loc.T("camp.would_you_show_me_i_d_like") } },
        { 3 * RosterSize + 5, new[] {
            Loc.T("camp.there_are_old_tally_marks_behind_my"),
            Loc.T("camp.someone_was_counting_days_here_before_we"),
            Loc.T("camp.i_d_like_to_believe_they_stopped") } },
        // Elsa / Anon Chihaya: outgoing and image-conscious, insecure but proactive; likes company and making occasions.
        { 4 * RosterSize + 0, new[] {
            Loc.T("camp.we_should_have_a_proper_dinner_night"),
            Loc.T("camp.i_ll_handle_the_invitations_yes_i"),
            Loc.T("camp.an_invitation_makes_it_an_occasion_you") } },
        { 4 * RosterSize + 1, new[] {
            Loc.T("camp.i_tried_sliding_down_that_icy_slope"),
            Loc.T("camp.actually_good_thing_you_didn_t_i"),
            Loc.T("camp.come_with_me_tomorrow_you_can_laugh") } },
        { 4 * RosterSize + 2, new[] {
            Loc.T("camp.i_made_up_a_song_for_counting"),
            Loc.T("camp.lanterns_blankets_biscuits_oh_i_forgot_what"),
            Loc.T("camp.you_re_already_asleep_wow_tough_audience") } },
        { 4 * RosterSize + 3, new[] {
            Loc.T("camp.does_the_air_feel_damp_to_you"),
            Loc.T("camp.i_miss_putting_clothes_outside_and_having"),
            Loc.T("camp.we_should_save_a_good_spot_for") } },
        { 4 * RosterSize + 5, new[] {
            Loc.T("camp.those_miners_helmets_are_awful_you_can"),
            Loc.T("camp.i_d_feel_braver_if_i_could"),
            Loc.T("camp.you_don_t_have_to_answer_i") } },
        // Hulk / Jules Winnfield: measured authority and dry humor; food, rituals, restraint, and unvarnished observations.
        { 5 * RosterSize + 0, new[] {
            Loc.T("camp.that_stew_needs_pepper_don_t_argue"),
            Loc.T("camp.there_see_a_warm_meal_deserves_more"),
            Loc.T("camp.leave_the_pot_i_ll_wash_it") } },
        { 5 * RosterSize + 1, new[] {
            Loc.T("camp.i_came_to_this_corner_for_a"),
            Loc.T("camp.can_t_clear_my_throat_without_the"),
            Loc.T("camp.you_found_a_quiet_place_to_sleep") } },
        { 5 * RosterSize + 2, new[] {
            Loc.T("camp.you_hear_that_hook_scrape_before_the"),
            Loc.T("camp.that_s_when_you_leave_your_legs"),
            Loc.T("camp.i_ll_carry_the_acorn_if_that") } },
        { 5 * RosterSize + 3, new[] {
            Loc.T("camp.found_a_deck_of_cards_in_a"),
            Loc.T("camp.makes_for_an_interesting_game_if_you"),
            Loc.T("camp.bring_something_to_drink_we_ll_argue") } },
        { 5 * RosterSize + 4, new[] {
            Loc.T("camp.i_stood_by_the_gate_this_morning"),
            Loc.T("camp.could_ve_been_nothing_stood_there_a"),
            Loc.T("camp.if_it_s_there_tomorrow_i_ll") } },
    }; return ConversationsLocalized; } }

    static Dictionary<int, string[]> ConversationsLocalized;
    static int ConversationsLocalizedRevision = -1;

    public static string GetLine(int speaker, int visitor, int turn)
    {
        if (speaker < 0 || speaker >= RosterSize || visitor < 0 || visitor >= RosterSize || turn < 0)
            return string.Empty;
        string[] lines;
        return Conversations.TryGetValue(speaker * RosterSize + visitor, out lines)
            ? lines[turn % lines.Length] : string.Empty;
    }
}
