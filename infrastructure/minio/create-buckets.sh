#!/bin/sh
set -eu

mc alias set local http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD"

for bucket in media-private media-public media-quarantine analytics; do
  mc mb --ignore-existing "local/$bucket"
done

mc anonymous set none local/media-private
mc anonymous set download local/media-public
mc anonymous set none local/media-quarantine
mc anonymous set none local/analytics

