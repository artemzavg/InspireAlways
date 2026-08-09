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
};
