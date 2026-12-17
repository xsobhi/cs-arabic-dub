#!/usr/bin/perl
# Loudness stats for GoldSrc WAVs (8-bit unsigned or 16-bit PCM, mono).
# usage: perl tools/stats.pl <dir-or-files...>   -> name, dur, peak dBFS, active RMS dBFS
use strict; use warnings;
my @files = map { -d $_ ? glob("$_/*.wav") : $_ } @ARGV;
my (@act);
for my $f (sort @files) {
    open my $fh, '<:raw', $f or next; local $/; my $d = <$fh>; close $fh;
    my ($bits, $ch, $rate, $data);
    my $p = 12;
    while ($p + 8 <= length $d) {
        my ($id, $len) = unpack 'a4 V', substr($d, $p, 8);
        if ($id eq 'fmt ') { ($ch, $rate) = unpack 'x2 v V', substr($d, $p + 8, 8); $bits = unpack 'v', substr($d, $p + 22, 2); }
        elsif ($id eq 'data') { $data = substr($d, $p + 8, $len); last; }
        $p += 8 + $len + ($len & 1);
    }
    next unless defined $data;
    my @s = $bits == 8 ? map { ($_ - 128) / 128 } unpack('C*', $data) : map { $_ / 32768 } unpack('s<*', $data);
    my $peak = 0; for (@s) { my $a = abs; $peak = $a if $a > $peak }
    # active RMS: 20 ms frames whose RMS is within 30 dB of the loudest frame
    my $w = int($rate / 50); my @fr;
    for (my $i = 0; $i + $w <= @s; $i += $w) { my $acc = 0; $acc += $_ * $_ for @s[$i .. $i + $w - 1]; push @fr, $acc / $w }
    my ($mx) = sort { $b <=> $a } @fr; $mx ||= 1e-12;
    my @a = grep { $_ > $mx / 1000 } @fr; my $sum = 0; $sum += $_ for @a;
    my $rms = @a ? sqrt($sum / @a) : 1e-9;
    my $n = $f; $n =~ s{.*[/\\]}{}; $n =~ s/\.wav$//;
    printf "%s\t%.2fs\t%dbit\tpeak %.1f\trms %.1f\n", $n, @s / $rate, $bits, 20 * log($peak || 1e-9) / log(10), 20 * log($rms) / log(10);
    push @act, 20 * log($rms) / log(10);
}
@act = sort { $a <=> $b } @act;
printf STDERR "files=%d  active-RMS dBFS: median %.1f  min %.1f  max %.1f\n", scalar @act, $act[@act / 2], $act[0], $act[-1] if @act;
