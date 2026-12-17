#!/usr/bin/perl
# Extract "key" "value" pairs from Valve VGUI2 localisation files (already converted to UTF-8).
# Values may span lines. Output: key<TAB>value(\n as literal \n, tabs as \t)<TAB>sourcefile ; first occurrence wins.
use strict; use warnings; binmode STDOUT, ':utf8';
my %seen;
for my $f (@ARGV) {
  open my $fh, '<:utf8', $f or die "$f: $!"; my $t = do { local $/; <$fh> }; close $fh;
  (my $src = $f) =~ s{.*[/\\]}{};
  my @tok; my $depth = 0;
  while ($t =~ m{\G(?:\s+|//[^\n]*|(\{)|(\})|"((?:[^"\\]|\\.)*)"|([^\s"{}]+))}gcs) {
    if (defined $1) { $depth++; @tok = (); }
    elsif (defined $2) { $depth--; @tok = (); }
    elsif (defined $3 || defined $4) {
      push @tok, defined $3 ? $3 : $4;
      if (@tok == 2) {
        my ($k, $v) = @tok; @tok = ();
        next if $depth < 2 || $k =~ /^\[/ || $seen{lc $k}++;
        $v =~ s/\r//g; $v =~ s/\n/\\n/g; $v =~ s/\t/\\t/g;
        print "$k\t$v\t$src\n";
      }
    }
  }
}
