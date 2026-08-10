export type FeedAuthor = {
  id: string;
  name: string;
  handle: string;
  initials: string;
  accent: string;
  verified?: boolean;
};

export type FeedItem = {
  id: string;
  author: FeedAuthor;
  publishedAt: string;
  title: string;
  excerpt: string;
  topic: string;
  readTime: string;
  reactions: number;
  comments: number;
  saved?: boolean;
  access: "public" | "members";
  visual?: "violet" | "peach" | "mint";
};

export type CreatorSuggestion = FeedAuthor & {
  specialty: string;
  followers: string;
};

export type HomeResponse = {
  greetingName: string;
  unreadNotifications: number;
  activeMemberships: number;
  items: FeedItem[];
  suggestions: CreatorSuggestion[];
  nextCursor: string | null;
};

export type ApiProblem = {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  traceId?: string;
  accountId?: string;
  errors?: Record<string, string[]>;
};

export type RegisterAccountInput = {
  email: string;
  handle: string;
  displayName: string;
  password: string;
  locale?: string;
  timeZone?: string;
};

export type RegisterAccountResponse = {
  accountId: string;
  verificationExpiresAt: string;
};

export type Account = {
  id: string;
  email: string;
  handle: string;
  displayName: string;
  locale: string;
  timeZone: string;
  status: "active" | "suspended" | "deletionRequested" | "deleted";
  emailVerified: boolean;
  createdAt: string;
};

export type LoginResponse = {
  account: Account;
};

export type CreatorActivation = {
  accountId: string;
  status: "activating" | "active";
  activatedAt: string | null;
};

export type CreatorStatistics = {
  totalSubscribers: number;
  activeSubscribers: number;
  publishedPosts: number;
  tierCount: number;
};

export type SubscriptionTier = {
  id: string;
  name: string;
  description: string | null;
  monthlyPriceMinor: number;
  currency: string;
  subscriberCount: number;
  status: "draft" | "published" | "archived";
};

export type CreatorDashboard = {
  creatorId: string;
  status: "active";
  activatedAt: string;
  statistics: CreatorStatistics;
  tiers: SubscriptionTier[];
};

export type CreateSubscriptionTierInput = {
  name: string;
  description?: string;
  monthlyPriceMinor: number;
  currency: string;
};

export type PublicCreatorProfile = {
  creatorId: string;
  displayName: string;
  handle: string;
  createdAt: string;
  statistics: CreatorStatistics;
  tiers: SubscriptionTier[];
};

export type Membership = {
  id: string;
  subscriberId: string;
  creatorId: string;
  tierId: string;
  tierName: string;
  monthlyPriceMinor: number;
  currency: string;
  status: "pendingPayment" | "active";
  checkoutRequired: boolean;
  checkoutUrl: string | null;
  createdAt: string;
};
