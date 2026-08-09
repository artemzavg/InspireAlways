#!/bin/bash
set -euo pipefail

topics=(
  "account.lifecycle.v1:3"
  "creator.catalog.v1:3"
  "content.lifecycle.v1:6"
  "media.lifecycle.v1:6"
  "membership.lifecycle.v1:6"
  "billing.lifecycle.v1:6"
  "ledger.lifecycle.v1:3"
  "engagement.activity.v1:12"
  "messaging.activity.v1:12"
  "moderation.lifecycle.v1:3"
  "notification.requested.v1:12"
  "notification.lifecycle.v1:6"
  "analytics.activity.v1:24"
  "analytics.lifecycle.v1:6"
  "integration.lifecycle.v1:6"
)

for definition in "${topics[@]}"; do
  topic="${definition%%:*}"
  partitions="${definition##*:}"
  /opt/kafka/bin/kafka-topics.sh \
    --bootstrap-server kafka:29092 \
    --create \
    --if-not-exists \
    --topic "$topic" \
    --partitions "$partitions" \
    --replication-factor 1

  /opt/kafka/bin/kafka-topics.sh \
    --bootstrap-server kafka:29092 \
    --create \
    --if-not-exists \
    --topic "$topic.dlq" \
    --partitions "$partitions" \
    --replication-factor 1
done
