#!/usr/bin/env bash
# Parallel Scribe verification: prints name<TAB>expected<TAB>heard<TAB>similarity
tsv="$1"; dir="$2"; out="$3"
export KEY="${ELEVENLABS_API_KEY:-$(tr -d '\r\n ' < 11labs-key.txt)}" DIR="$dir"
grep -v '^#' "$tsv" | grep -v '^\s*$' | cut -f1 | xargs -P 6 -I{} bash -c '
  h=$(curl -s -X POST "https://api.elevenlabs.io/v1/speech-to-text" -H "xi-api-key: $KEY" \
      -F model_id=scribe_v2 -F language_code=ar -F tag_audio_events=false -F "file=@$DIR/{}.wav" \
      | perl -CS -ne "print \$1 if /\"text\":\"((?:[^\"\\\\]|\\\\.)*)\",\"words\"/")
  printf "%s\t%s\n" "{}" "$h"' > "$out.heard"
perl -CSD -e '
  use utf8; my %exp; open T,"<:encoding(UTF-8)",$ARGV[0]; while(<T>){chomp; s/\r//; next if /^#/||!/\S/; my @f=split /\t/; $exp{$f[0]}=$f[2];}
  sub norm { my $s=shift; $s =~ s/[\x{064B}-\x{065F}\x{0670}]//g; $s =~ s/[أإآ]/ا/g; $s =~ s/ى/ي/g; $s =~ s/ة/ه/g; $s =~ s/[^\p{Arabic}\p{L}]//g; $s =~ s/[،؟]//g; return $s; }
  sub lev { my ($a,$b)=@_; my @a=split//,$a; my @b=split//,$b; my @d=(0..@b); for my $i(1..@a){ my @n=($i); for my $j(1..@b){ my $c=$a[$i-1] eq $b[$j-1]?0:1; my $m=$d[$j]+1; $m=$n[$j-1]+1 if $n[$j-1]+1<$m; $m=$d[$j-1]+$c if $d[$j-1]+$c<$m; push @n,$m;} @d=@n;} return $d[-1]; }
  open H,"<:encoding(UTF-8)",$ARGV[1]; my @rows;
  while(<H>){chomp; my ($n,$h)=split /\t/,$_,2; $h//= ""; my ($e1,$h1)=(norm($exp{$n}),norm($h)); my $L=length($e1)>length($h1)?length($e1):length($h1); my $sim=$L? 1-lev($e1,$h1)/$L : 1; push @rows, sprintf("%s\t%s\t%s\t%.2f",$n,$exp{$n},$h,$sim);}
  print "$_\n" for sort { (split /\t/,$a)[3] <=> (split /\t/,$b)[3] } @rows;
' "$tsv" "$out.heard" > "$out"
