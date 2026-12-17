#!/usr/bin/perl
# loc_check.pl <source.tsv key\tenglish> <translated.tsv key\tarabic>  -> lists problems, exit 1 if any
use strict; use warnings; use utf8; binmode STDOUT, ':utf8';
my ($srcf, $trf) = @ARGV;
open my $s, '<:utf8', $srcf or die; open my $t, '<:utf8', $trf or die "$trf: $!";
my @src = map { chomp; s/\r//; [split /\t/, $_, -1] } grep { /\S/ } <$s>;
my @tr  = map { chomp; s/\r//; [split /\t/, $_, -1] } grep { /\S/ } <$t>;
my $bad = 0; my $say = sub { print "$_[0]\t$_[1]\n"; $bad++ };
$say->('FILE', "line count " . scalar(@tr) . " != " . scalar(@src)) if @tr != @src;
my %tr = map { $_->[0] => $_->[1] } @tr;
for my $r (@src) {
  my ($k, $en) = @$r; my $ar = $tr{$k};
  if (!defined $ar) { $say->($k, 'missing'); next }
  if ($ar eq '' && $en ne '') { $say->($k, 'empty'); next }
  my $ph = sub { my $x = shift; join ' ', sort ($x =~ /%(?:s\d?|d|i|c|%)/g) };
  $say->($k, "placeholders [" . $ph->($en) . "] vs [" . $ph->($ar) . "]") if $ph->($en) ne $ph->($ar);
  my $nl = sub { my @m = ($_[0] =~ /\\n/g); scalar @m };
  $say->($k, "\\n count " . $nl->($en) . " vs " . $nl->($ar)) if $nl->($en) != $nl->($ar);
  my $cc = sub { join '', ($_[0] =~ /([\x01-\x04])/g) };
  $say->($k, 'control chars differ') if $cc->($en) ne $cc->($ar);
  $say->($k, 'hotkey &digit prefix lost') if $en =~ /^&\d/ && $ar !~ /^&\d/;
  $say->($k, 'Arabic-Indic digits used') if $ar =~ /[\x{0660}-\x{0669}\x{06F0}-\x{06F9}]/;
  $say->($k, 'tab inside value') if $ar =~ /\t/;
  my $q = sub { my @m = ($_[0] =~ /\\"/g); scalar @m };
  $say->($k, 'escaped-quote count differs') if $q->($en) != $q->($ar);
  $say->($k, 'bare double quote (use \\")') if $ar =~ /(?<!\\)"/;
}
print $bad ? "PROBLEMS: $bad\n" : "OK: " . scalar(@src) . " strings\n";
exit($bad ? 1 : 0);
