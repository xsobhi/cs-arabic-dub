#!/usr/bin/perl
# Replace the Arabic (3rd) column for given keys in a TSV file.
# usage: perl tools/set_line.pl file.tsv key=arabic [key=arabic ...]
use strict; use warnings; use utf8;
use open qw(:std :encoding(UTF-8));
my $file = shift;
my %set;
for (@ARGV) { utf8::decode($_) unless utf8::is_utf8($_); my ($k, $v) = split /=/, $_, 2; $set{$k} = $v; }
open my $in, '<:raw', $file or die $!;
my @lines = <$in>; close $in;
my %done;
for (@lines) {
    my $l = $_;
    my ($k) = $l =~ /^([^\t#]+)\t/ or next;
    next unless exists $set{$k};
    my @f = split /\t/, $l, 3;
    my $nl = $l =~ /\r\n$/ ? "\r\n" : "\n";
    my $v = $set{$k}; utf8::encode($v);
    $_ = "$f[0]\t$f[1]\t$v$nl";
    $done{$k} = 1;
}
open my $out, '>:raw', $file or die $!;
print $out @lines; close $out;
for (sort keys %set) { print(($done{$_} ? "set " : "NOT FOUND ") . "$_\n"); }
