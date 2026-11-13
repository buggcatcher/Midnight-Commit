import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Observable } from 'rxjs';
import { describeApiError } from '../api/api-error';
import { AuthService } from '../auth/auth.service';
import { GameSummary } from '../models/game.models';

/**
 * Preferiti dell'utente collegato.
 * Tiene in memoria il solo insieme degli id (per disegnare i cuori in ogni pagina) e lo
 * aggiorna in modo "ottimistico": il cuore cambia subito, e torna indietro se il server rifiuta.
 */
@Injectable({ providedIn: 'root' })
export class FavoritesStore {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly base = '/api/v1/favorites';

  private readonly ids = signal<ReadonlySet<number>>(new Set());
  private readonly busy = signal<ReadonlySet<number>>(new Set());

  readonly count = computed(() => this.ids().size);
  /** true quando gli id dell'utente collegato sono arrivati dal server. */
  readonly loaded = signal(false);
  /** Ultimo errore di un'aggiunta/rimozione, da mostrare all'utente. */
  readonly error = signal<string | null>(null);

  constructor() {
    // A ogni cambio di utente (login, logout) si ricaricano gli id.
    effect(() => {
      const userId = this.auth.user()?.id;
      untracked(() => {
        this.loaded.set(false);
        this.ids.set(new Set());
        if (userId) {
          this.loadIds();
        }
      });
    });
  }

  has(gameId: number): boolean {
    return this.ids().has(gameId);
  }

  isBusy(gameId: number): boolean {
    return this.busy().has(gameId);
  }

  /** Schede complete dei preferiti, dal più recente (per la pagina Preferiti). */
  list(): Observable<GameSummary[]> {
    return this.http.get<GameSummary[]>(this.base);
  }

  toggle(gameId: number): void {
    if (!this.auth.isLoggedIn()) {
      this.auth.login();
      return;
    }
    if (this.isBusy(gameId)) {
      return;
    }

    const adding = !this.has(gameId);
    this.error.set(null);
    this.setId(gameId, adding);
    this.busy.update((set) => with_(set, gameId, true));

    const request = adding
      ? this.http.put<void>(`${this.base}/${gameId}`, null)
      : this.http.delete<void>(`${this.base}/${gameId}`);

    request.subscribe({
      next: () => this.busy.update((set) => with_(set, gameId, false)),
      error: (err: unknown) => {
        this.setId(gameId, !adding); // annulla l'aggiornamento ottimistico
        this.busy.update((set) => with_(set, gameId, false));
        if (err instanceof HttpErrorResponse && err.status === 401) {
          this.auth.sessionExpired();
          this.error.set('La sessione è scaduta: accedi di nuovo.');
        } else {
          this.error.set(describeApiError(err));
        }
      },
    });
  }

  private loadIds(): void {
    this.http.get<number[]>(`${this.base}/ids`).subscribe({
      next: (ids) => {
        this.ids.set(new Set(ids));
        this.loaded.set(true);
      },
      error: (err: unknown) => {
        if (err instanceof HttpErrorResponse && err.status === 401) {
          this.auth.sessionExpired();
        }
      },
    });
  }

  private setId(gameId: number, present: boolean): void {
    this.ids.update((set) => with_(set, gameId, present));
  }
}

/** Copia dell'insieme con l'elemento aggiunto o tolto (i signal vogliono un nuovo riferimento). */
function with_(set: ReadonlySet<number>, id: number, present: boolean): ReadonlySet<number> {
  const next = new Set(set);
  if (present) {
    next.add(id);
  } else {
    next.delete(id);
  }
  return next;
}
