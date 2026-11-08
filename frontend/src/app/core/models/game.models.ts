// Contratto dell'API backend (/api/v1). Specchia i DTO C# in Features/Games/GameDtos.cs:
// se cambia un DTO lato server, va aggiornato qui (o generato dal documento OpenAPI).

/** Data ISO senza orario, es. "2015-05-19". */
export type IsoDate = string;

export interface GameSummary {
  id: number;
  name: string;
  slug: string | null;
  coverUrl: string | null;
  releaseDate: IsoDate | null;
  /** Voto complessivo 0-100. */
  rating: number | null;
  ratingCount: number | null;
  genres: string[];
  platforms: string[];
}

export interface Screenshot {
  thumbnailUrl: string;
  fullUrl: string;
}

export interface Video {
  youTubeId: string;
  name: string | null;
}

export interface GameDetail {
  id: number;
  name: string;
  slug: string | null;
  summary: string | null;
  storyline: string | null;
  coverUrl: string | null;
  backgroundUrl: string | null;
  releaseDate: IsoDate | null;
  rating: number | null;
  ratingCount: number | null;
  criticRating: number | null;
  genres: string[];
  themes: string[];
  gameModes: string[];
  platforms: string[];
  developers: string[];
  publishers: string[];
  screenshots: Screenshot[];
  videos: Video[];
  websites: string[];
  similarGames: GameSummary[];
  igdbUrl: string | null;
}

export interface Lookup {
  id: number;
  name: string;
  slug: string | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number | null;
  totalPages: number | null;
}

export type CatalogSort = 'popular' | 'rating' | 'newest' | 'name';

export const CATALOG_SORTS: readonly { value: CatalogSort; label: string }[] = [
  { value: 'popular', label: 'Più popolari' },
  { value: 'rating', label: 'Voto più alto' },
  { value: 'newest', label: 'Uscite recenti' },
  { value: 'name', label: 'Nome (A-Z)' },
];

export type GameListKind = 'popular' | 'top-rated' | 'upcoming' | 'new-releases';

export interface CatalogQuery {
  search?: string | null;
  genre?: number | null;
  platform?: number | null;
  sort?: CatalogSort | null;
  page?: number | null;
  pageSize?: number | null;
}
