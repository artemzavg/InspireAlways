import type { Metadata } from "next";
import { AppProviders } from "../../providers";
import { SubscriptionTiersScreen } from "../../ui/subscription-tiers-screen";

export const metadata: Metadata = { title: "Уровни подписки — Inspire Always" };

export default function SubscriptionTiersPage() {
  return <AppProviders><SubscriptionTiersScreen /></AppProviders>;
}
