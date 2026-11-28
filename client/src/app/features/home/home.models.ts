export interface Page<T> {
  items: T[];
  limit: number;
  offset: number;
  total: number;
  hasMore: boolean;
}

export type ReviewSort = 'popular' | 'recent' | 'top';

export const reviewSortOptions: readonly { value: ReviewSort; label: string }[] = [
  { value: 'popular', label: 'Mais curtidas' },
  { value: 'recent', label: 'Mais recentes' },
  { value: 'top', label: 'Maior nota' },
];

export interface MusicReference {
  provider: string;
  type: 'album' | 'track';
  externalId: string;
}

export interface Review {
  id: string;
  author: { username: string; displayName: string; avatarUrl?: string | null };
  item: MusicReference;
  score: number | null;
  review: string | null;
  createdAt: string;
  updatedAt: string | null;
  likesCount?: number;
  likedByMe?: boolean;
}

export interface MusicItem extends MusicReference {
  title: string;
  artists: string[];
  coverUrl: string | null;
  spotifyUrl: string | null;
}

export interface MusicRecommendation {
  item: MusicReference;
  averageScore: number;
  reviewCount: number;
}

export interface Connections {
  isFollowing: boolean;
  followersCount: number;
  followingCount: number;
}

export interface UserSearchResult {
  username: string;
  displayName: string;
  bio: string | null;
  avatarUrl: string | null;
}

export const musicKey = (item: MusicReference) =>
  `${item.provider}:${item.type}:${item.externalId}`;

export function coverUrl(value: string | null): string | null {
  try {
    const url = new URL(value ?? '');
    return url.protocol === 'https:' && !url.username && !url.password ? url.href : null;
  } catch {
    return null;
  }
}

export function spotifyUrl(item: MusicItem): string | null {
  try {
    const url = new URL(item.spotifyUrl ?? '');
    return url.origin === 'https://open.spotify.com' &&
      !url.username &&
      !url.password &&
      url.pathname === `/${item.type}/${item.externalId}`
      ? url.href
      : null;
  } catch {
    return null;
  }
}
