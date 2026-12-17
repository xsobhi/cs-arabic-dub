#!/usr/bin/perl
# Writes the eleven v4 acting tag (4th TSV column) for every line, from name-based rules.
# usage: perl tools/apply_tags.pl data/radio.tsv data/bot.tsv data/radio_czero.tsv data/bot_extra.tsv
# Re-run after adding lines; a tag already present in the file is kept unless --force.
use strict; use warnings;

my $force = grep { $_ eq '--force' } @ARGV;
@ARGV = grep { $_ ne '--force' } @ARGV;

# first matching rule wins
my @rules = (
  # ---- radio commands (cstrike/sound/radio)
  [qr/^(blow|com_go|ct_coverme|ct_fireinhole|fallback|flankthem|followme|getout|regroup|stormfront|ct_backup|letsgo|go|moveout|locknload|circleback|elim)$/, '[shouting]'],
  [qr/^(ct_enemys|fireassis|hitassist|ct_imhit|hosdown|matedown|enemydown|vip|escaped)$/, '[urgent]'],
  [qr/^(ctwin|terwin|bombpl|bombdef|rescued|rounddraw)$/, '[firm, announcing]'],
  [qr/^(ct_affirm|roger|negative|clear|ct_inpos|ct_point|ct_reportingin|com_reportin|com_getinpos|com_followcom|position|sticktog|takepoint|meetme)$/, '[firm]'],
  # ---- bot chatter
  [qr/^pain\d+$|^aah$/, '[pained]'],
  [qr/^(a_bunch_of_them|theyre_all_over_the_place2|theyre_everywhere2|theres_too_many.*|too_many2|the_actions_hot_here)$/, '[shouting]'],
  [qr/^its_a_party$/, '[excited]'],
  [qr/^(one_guy|two_of_them|three|three_of_them)$/, '[urgent]'],
  [qr/^(attacking.*|engaging_enemies|in_combat2?|returning_fire)$/, '[shouting]'],
  [qr/^(enemy_down2?|hes_dead|hes_down|got_him|dropped_him|killed_him|took_him_.*|hes_done|neutralized)$/, '[firm]'],
  [qr/^(ruined_his_day|wasted_him|made_him_cry|hes_broken)$/, '[cocky]'],
  [qr/^(he_got_away2?|i_dont_know_where_he_went|i_lost_him)$/, '[frustrated]'],
  [qr/^(taking_fire_need_assistance2|help|need_help2?|im_in_trouble|they_got_me_pinned_down_here|im_pinned_down|i_could_use_some_help.*)$/, '[panicked, shouting]'],
  [qr/^(defusing.*|planting.*|the_bombs_.*|theres_the_bomb2?|bombs_on_the_ground.*|the_bomb_is_.*|they_dropped_the_bomb|wheres_the_bomb\d?|where_is_it|we_gotta_find_that_bomb|i_see_our_target|target_spotted|target_acquired)$/, '[urgent]'],
  [qr/^(i_see_the_bomber|theres_the_bomber|hes_got_the_bomb2?|they_took_the_bomb2?|they_got_the_bomb|they_picked_up_the_bomb|theyre_.*_hostages|hostages2|sniper2?|watch_it_theres_a_sniper|cover_me2?|the_commander_is_down.*|weve_lost_the_commander|hold_your_fire)$/, '[shouting]'],
  [qr/^(hes_got_the_package|spotted_the_delivery_boy)$/, '[sarcastic]'],
  [qr/^(we_need_you_to_defuse_that_bomb_sir|please_defuse_the_bomb_sir|sir_defuse_the_bomb|time_is_running_out2?|uh_sir_the_bomb|theres_not_much_time_left)$/, '[panicked]'],
  [qr/^dont_worry_hell_get_it$/, '[nervous]'],
  [qr/^(i_wasnt_worried_for_a_minute|that_was_a_close_one|whew_that_was_close)$/, '[relieved]'],
  [qr/^(they_took_the_hostages|theyve_got_the_hostages|the_hostages_are_gone|hostage_down)$/, '[shocked]'],
  [qr/^(good_job_team|nice_work_team|way_to_be_team|well_done|yesss2?|yea_baby|whoo2?|oh_yea2?|owned|we_owned_them)$/, '[excited]'],
  [qr/^(i_am_dangerous|do_not_mess_with_me|this_is_my_house|they_never_knew_what_hit_them|thats_the_way_this_is_done|and_thats_how_its_done|i_got_more_where_that_came_from|who_wants_some_more|i_am_on_fire|look_out_brag|thats_right|whos_the_man)$/, '[cocky]'],
  [qr/^(come_out_wherever_you_are|where_are_you_hiding|come_out_and_fight_like_a_man|come_to_papa)$/, '[taunting]'],
  [qr/^(they_wont_get_away2?|they_will_not_escape)$/, '[determined]'],
  [qr/^(whoa|uh_oh|oh_no|yikes|oh|oh_boy2?)$/, '[scared]'],
  [qr/^(what_happened|noo|oh_my_god|oh_man|oh_no_sad|what_have_you_done)$/, '[shocked]'],
  [qr/^(cut_it_out|what_are_you_doing|stop_it|ow_its_me|ow|ouch|im_on_your_side|hey2?)$/, '[angry]'],
  [qr/^(alright_lets_do_this|tag_them_and_bag_them|you_heard_the_man_lets_go)$/, '[shouting]'],
  [qr/^(got_the_sniper2?|sniper_down|took_out_the_sniper|the_sniper_is_dead)$/, '[triumphant]'],
  [qr/^(i_hear_them|hang_on_i_heard_something|i_hear_something|i_heard_them|i_heard_something_over_there)$/, '[whispering]'],
  [qr/^(ive_been_blinded|my_eyes|i_cant_see|im_blind)$/, '[pained, panicked]'],
  [qr/^(on_my_way2?|im_coming|hang_on_im_coming|be_right_there)$/, '[urgent]'],
  [qr/^(aw_hell|great|aww_man|thats_not_good)$/, '[frustrated]'],
  [qr/^(good_one.*|nice.*|good_shot.*|very_nice)$/, '[impressed]'],
  [qr/^(lets_wait_here|lets_hold_up_here_for_a_minute|im_gonna_hang_back|im_going_to_wait_here|im_waiting_here|all_quiet|nothing.*|i_got_nothing|theres_nobody_home|ok2?|alright2?|yea_ok|me_too)$/, '[calm]'],
  [qr/.*/, '[firm]'],   # places, reports, guard/camp/heading lines, yes/no, etc.
);

for my $file (@ARGV) {
    open my $in, '<:raw', $file or die "$file: $!";
    my @lines = <$in>; close $in;
    my $n = 0;
    for (@lines) {
        next if /^#/ || !/\S/;
        my $nl = /\r\n$/ ? "\r\n" : "\n";
        (my $l = $_) =~ s/\r?\n$//;
        my @f = split /\t/, $l, -1;
        next if @f < 3;
        next if @f > 3 && length $f[3] && !$force;
        my ($tag) = map { $_->[1] } grep { $f[0] =~ $_->[0] } @rules;
        $_ = join("\t", @f[0..2], $tag) . $nl;
        $n++;
    }
    open my $out, '>:raw', $file or die $!;
    print $out @lines; close $out;
    print "$file: tagged $n lines\n";
}
