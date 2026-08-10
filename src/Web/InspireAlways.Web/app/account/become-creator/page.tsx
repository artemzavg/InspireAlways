import type { Metadata } from "next";
import { AppProviders } from "../../providers";
import { BecomeCreatorScreen } from "../../ui/become-creator-screen";

export const metadata: Metadata = { title: "Стать автором — Inspire Always" };

export default function BecomeCreatorPage() {
  return <AppProviders><BecomeCreatorScreen /></AppProviders>;
}
