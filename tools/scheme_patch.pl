#!/usr/bin/perl
# scheme_patch.pl <in.res> <out.res> <font family> <tall scale> <fontfile>...
# Swaps the UI fonts of a VGUI2 scheme for an Arabic-capable family, scales sizes, turns on
# antialiasing, and registers the bundled TTFs via CustomFontFiles.
use strict; use warnings;
my ($in, $out, $family, $scale, @files) = @ARGV;
open my $fh, '<:raw', $in or die; my $s = do { local $/; <$fh> }; close $fh;
my $swap = qr/^(?:Verdana|Verdana Bold|Tahoma|Arial|Arial Bold|Trebuchet MS|Courier New)$/i;
my ($fonts, $n) = (0, 0);
# patch each innermost { } block inside the Fonts section
$s =~ s{(\n\tFonts\s*\{)(.*?)(\n\tBorders)}{
  my ($a, $body, $c) = ($1, $2, $3);
  $body =~ s{\{([^{}]*)\}}{
    my $blk = $1;
    if ($blk =~ /"name"\s+"([^"]+)"/ && $1 =~ $swap) {
      $n++;
      $blk =~ s/("name"\s+)"[^"]+"/$1"$family"/;
      $blk =~ s{("tall"\s+)"(\d+)"}{ $1 . '"' . int($2 * $scale + 0.5) . '"' }e;
      if ($blk =~ /"weight"\s+"(\d+)"/ && $1 < 700) { $blk =~ s/("weight"\s+)"\d+"/$1"700"/ } elsif ($blk !~ /"weight"/) { $blk =~ s/(\s*)$/\n\t\t\t\t"weight"\t"700"$1/ }
      if ($blk =~ /"antialias"/) { $blk =~ s/("antialias"\s+)"\d"/$1"1"/ } else { $blk =~ s/(\s*)$/\n\t\t\t\t"antialias"\t"1"$1/ }
    }
    "{$blk}" }gse;
  "$a$body$c" }se or die "no Fonts section";
my $list = join '', map { my $i = $_ + 21; "\t\t\"$i\"\t\t\"$files[$_]\"\r\n" } 0 .. $#files;
if ($s =~ /\n\tCustomFontFiles\s*\{/) { $s =~ s/(\n\tCustomFontFiles\s*\{[^}]*?)(\r?\n\t\})/$1\r\n$list$2/ }
else { $s =~ s/(\r?\n\}\s*)$/\r\n\tCustomFontFiles\r\n\t{\r\n$list\t}$1/ or die "no end" }
open my $o, '>:raw', $out or die; print $o $s; close $o;
print STDERR "fonts swapped: $n -> $out\n";
