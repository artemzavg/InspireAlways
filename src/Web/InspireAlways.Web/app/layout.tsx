import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "Inspire Always — ближе к тем, кто вдохновляет",
  description:
    "Пространство для авторов и людей, которым важно их творчество.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="ru" suppressHydrationWarning>
      <body>{children}</body>
    </html>
  );
}
