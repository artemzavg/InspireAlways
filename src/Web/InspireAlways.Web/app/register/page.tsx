import type { Metadata } from "next";
import { RegisterScreen } from "../ui/register-screen";

export const metadata: Metadata = { title: "Создать аккаунт — Inspire Always" };

export default function RegisterPage() {
  return <RegisterScreen />;
}
