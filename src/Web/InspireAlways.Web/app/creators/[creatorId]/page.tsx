import type { Metadata } from "next";
import { AppProviders } from "../../providers";
import { PublicCreatorScreen } from "../../ui/public-creator-screen";

export const metadata: Metadata = { title: "Профиль автора — Inspire Always" };

export default async function PublicCreatorPage({ params }: { params: Promise<{ creatorId: string }> }) {
  const { creatorId } = await params;
  return <AppProviders><PublicCreatorScreen creatorId={creatorId} /></AppProviders>;
}
