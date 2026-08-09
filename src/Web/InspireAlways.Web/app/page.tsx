import { AppProviders } from "./providers";
import { HomeScreen } from "./ui/home-screen";

export default function Home() {
  return (
    <AppProviders>
      <HomeScreen />
    </AppProviders>
  );
}
