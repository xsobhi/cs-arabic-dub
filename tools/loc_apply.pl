#!/usr/bin/perl
# loc_apply.pl <orig UTF-16 .txt> <visual.tsv key\tvalue> <out UTF-16 .txt> [addkeys.tsv]
# Replaces values of matching keys in a Valve VGUI2 localisation file; keys from addkeys.tsv that the
# file lacks are appended to the Tokens block. Output is UTF-16LE with BOM.
use strict; use warnings; use Encode;
my ($in, $tsv, $out, $add) = @ARGV;
my %tr; open my $t, '<:utf8', $tsv or die; while (<$t>) { chomp; my ($k, $v) = split /\t/, $_, 2; $tr{lc $k} = $v if defined $v } close $t;
open my $fh, '<:raw', $in or die; my $raw = do { local $/; <$fh> }; close $fh;
my $s = decode('UTF-16LE', substr($raw, 0, 2) eq "\xFF\xFE" ? substr($raw, 2) : $raw);
my ($n, $depth, @tok, %have, $tokensEnd) = (0, 0);
my $res = '';
pos($s) = 0;
while ($s =~ m{\G(\s+|//[^\n]*|\{|\}|"(?:[^"\\]|\\.)*"|[^\s"{}]+)}gcs) {
  my $x = $1;
  if ($x eq '{') { $depth++; @tok = () }
  elsif ($x eq '}') { $depth--; @tok = (); $tokensEnd = length($res) if $depth == 1 && !defined $tokensEnd }
  elsif ($x =~ /^"/ || $x !~ /^(\s|\/\/)/) {
    push @tok, $x;
    if (@tok == 2) {
      my $k = $tok[0]; $k =~ s/^"|"$//g; @tok = ();
      $have{lc $k} = 1;
      if ($depth == 2 && $k !~ /^\[/ && exists $tr{lc $k}) { $x = "\"$tr{lc $k}\""; $n++ }
    }
  }
  $res .= $x;
}
die "parse stopped at " . pos($s) if (pos($s) // 0) < length $s;
my $added = 0;
if ($add && defined $tokensEnd) {
  my $ins = '';
  open my $a, '<:utf8', $add or die; while (<$a>) { chomp; my ($k) = split /\t/; next if !$k || $have{lc $k} || !exists $tr{lc $k}; $ins .= "\"$k\"\t\t\"$tr{lc $k}\"\r\n"; $added++ } close $a;
  # insert just before the closing brace of the Tokens block
  my $pre = substr($res, 0, $tokensEnd); my $post = substr($res, $tokensEnd);
  $post =~ s/^\}/$ins}/ or die "no tokens end"; $res = $pre . $post;
}
open my $o, '>:raw', $out or die; print $o "\xFF\xFE", encode('UTF-16LE', $res); close $o;
print STDERR "replaced $n, added $added -> $out\n";
