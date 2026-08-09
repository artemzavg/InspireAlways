import type { Metadata } from "next";
import { AppProviders } from "../providers";
import { AccountScreen } from "../ui/account-screen";

export const metadata: Metadata = { title: "Мой аккаунт — Inspire Always" };

export default function AccountPage() {
  return <AppProviders><AccountScreen /></AppProviders>;
}
