#!/usr/bin/perl
# Builds preview.html: every dubbed line with English, Arabic and an audio player.
# usage: perl tools/make_preview.pl > preview.html   (run from repo root, after building audio)
use strict; use warnings; use utf8;
use open qw(:std :encoding(UTF-8));

sub rows {
    my ($tsv, $dir) = @_;
    my @r;
    open my $f, '<:encoding(UTF-8)', $tsv or die "$tsv: $!";
    while (<$f>) {
        s/\r?\n$//;
        next if /^#/ || !/\S/;
        my ($n, $en, $ar) = split /\t/;
        push @r, [$n, $en, $ar, "$dir/$n.wav"];
    }
    return @r;
}
sub esc { my $s = shift; $s =~ s/&/&amp;/g; $s =~ s/</&lt;/g; $s =~ s/>/&gt;/g; return $s; }

my @sections = (
    ["أوامر الراديو — Radio commands (Z / X / C, round start, bomb, hostages)", [rows('data/radio.tsv', 'build/cstrike/sound/radio'), rows('data/radio_czero.tsv', 'build/czero/sound/radio')]],
    ["كلام البوتات — Bot chatter", [rows('data/bot.tsv', 'build/czero/sound/radio/bot')]],
    ["أصوات الألم (CS 1.6 بدون CZ) — Grunts used only when CZ is not installed", [rows('data/bot_extra.tsv', 'build/bot_extra')]],
);

print <<'HTML';
<!DOCTYPE html>
<html lang="ar"><head><meta charset="utf-8"><title>CS Arabic Dub — Preview</title>
<style>
 body{font-family:"Segoe UI",Tahoma,sans-serif;margin:0;background:#15171a;color:#e8e6e3}
 header{position:sticky;top:0;background:#1d2024;padding:14px 20px;border-bottom:1px solid #2c3036;display:flex;gap:16px;align-items:center;flex-wrap:wrap}
 h1{font-size:20px;margin:0;flex:1 1 auto}
 input{background:#111316;color:#e8e6e3;border:1px solid #3a3f46;border-radius:6px;padding:8px 10px;font-size:15px;width:260px}
 h2{font-size:17px;margin:26px 20px 8px;color:#f0b44c}
 table{border-collapse:collapse;width:calc(100% - 40px);margin:0 20px}
 td{padding:6px 10px;border-bottom:1px solid #25292e;vertical-align:middle}
 td.n{font-family:Consolas,monospace;color:#8b949e;font-size:13px;white-space:nowrap}
 td.en{color:#b8bcc2}
 td.ar{direction:rtl;text-align:right;font-size:19px}
 audio{height:32px;width:240px}
 tr:hover{background:#1c1f23}
 .hint{color:#8b949e;font-size:13px}
</style></head><body>
<header><h1>معاينة الدبلجة العربية — CS 1.6 &amp; Condition Zero</h1>
<input id="q" placeholder="ابحث / search…" oninput="filter()">
<span class="hint">Space = play/pause next row</span></header>
HTML

for my $s (@sections) {
    my ($title, $rows) = @$s;
    printf "<h2>%s (%d)</h2>\n<table>\n", esc($title), scalar @$rows;
    for my $r (@$rows) {
        my ($n, $en, $ar, $path) = @$r;
        printf qq{<tr><td class="n">%s</td><td class="en">%s</td><td class="ar">%s</td><td><audio controls preload="none" src="%s"></audio></td></tr>\n},
            esc($n), esc($en), esc($ar), esc($path);
    }
    print "</table>\n";
}

print <<'HTML';
<script>
function filter(){const q=document.getElementById('q').value.toLowerCase();
 document.querySelectorAll('tr').forEach(r=>{r.style.display=r.textContent.toLowerCase().includes(q)?'':'none'});}
// only one clip at a time
document.addEventListener('play',e=>{document.querySelectorAll('audio').forEach(a=>{if(a!==e.target)a.pause()})},true);
</script></body></html>
HTML
