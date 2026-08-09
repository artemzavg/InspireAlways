import type { Metadata } from "next";
import { LoginScreen } from "../ui/login-screen";

export const metadata: Metadata = { title: "Вход — Inspire Always" };

export default function LoginPage() {
  return <LoginScreen />;
}
