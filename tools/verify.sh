#!/usr/bin/env bash
# Transcribe generated wavs with ElevenLabs Scribe (Arabic) and print expected vs heard.
# usage: tools/verify.sh <lines.tsv> <wavdir> [names...]
tsv="$1"; dir="$2"; shift 2
KEY="${ELEVENLABS_API_KEY:-$(tr -d '\r\n ' < 11labs-key.txt)}"
grep -v '^#' "$tsv" | grep -v '^\s*$' | while IFS=$'\t' read -r name en ar tag; do
  if [ $# -gt 0 ] && ! printf '%s\n' "$@" | grep -qx "$name"; then continue; fi
  heard=$(curl -s -X POST "https://api.elevenlabs.io/v1/speech-to-text" -H "xi-api-key: $KEY" \
      -F model_id=scribe_v2 -F language_code=ar -F tag_audio_events=false -F "file=@$dir/$name.wav" \
    | perl -CS -ne 'print $1 if /"text":"((?:[^"\\]|\\.)*)","words"/')
  printf '%s\t%s\t%s\n' "$name" "$ar" "$heard"
done
