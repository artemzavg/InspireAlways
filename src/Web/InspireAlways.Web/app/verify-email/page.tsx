import type { Metadata } from "next";
import { VerifyEmailScreen } from "../ui/verify-email-screen";

export const metadata: Metadata = { title: "Подтверждение email — Inspire Always" };

export default async function VerifyEmailPage({
  searchParams,
}: {
  searchParams: Promise<{ accountId?: string; code?: string }>;
}) {
  const params = await searchParams;
  return <VerifyEmailScreen initialAccountId={params.accountId} initialCode={params.code} />;
}
