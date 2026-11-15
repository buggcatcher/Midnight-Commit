import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CatalogQuery,
  GameDetail,
  GameListKind,
  GameSummary,
  Lookup,
  PagedResult,
} from '../models/game.models';

/**
 * Client HTTP verso il NOSTRO backend. Il browser non parla mai con IGDB direttamente:
 * le credenziali Twitch restano sul server e IGDB non accetta comunque chiamate dal browser (CORS).
 * In sviluppo il proxy di Angular (proxy.conf.json) inoltra /api a http://localhost:5000.
 */
@Injectable({ providedIn: 'root' })
export class GamesApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1';

  search(query: CatalogQuery): Observable<PagedResult<GameSummary>> {
    return this.http.get<PagedResult<GameSummary>>(`${this.base}/games`, {
      params: toParams(query),
    });
  }

  list(kind: GameListKind, limit = 12): Observable<GameSummary[]> {
    return this.http.get<GameSummary[]>(`${this.base}/games/lists/${kind}`, {
      params: { limit },
    });
  }

  getById(id: number): Observable<GameDetail> {
    return this.http.get<GameDetail>(`${this.base}/games/${id}`);
  }

  random(excludeId?: number): Observable<GameDetail> {
    const params: Record<string, number> = excludeId ? { exclude: excludeId } : {};
    return this.http.get<GameDetail>(`${this.base}/games/random`, { params });
  }

  genres(): Observable<Lookup[]> {
    return this.http.get<Lookup[]>(`${this.base}/genres`);
  }

  platforms(): Observable<Lookup[]> {
    return this.http.get<Lookup[]>(`${this.base}/platforms`);
  }
}

/** Converte la query in parametri HTTP, omettendo i valori vuoti. */
function toParams(query: CatalogQuery): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== null && value !== undefined && value !== '') {
      params = params.set(key, String(value));
    }
  }
  return params;
}