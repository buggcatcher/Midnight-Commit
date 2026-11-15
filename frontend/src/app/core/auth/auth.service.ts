import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthUser } from '../models/auth-user.model';

/**
 * Stato della sessione. La sessione vive in un cookie HttpOnly impostato dal backend:
 * JavaScript non può leggerlo (né rubarlo), quindi per sapere chi è collegato si chiede /auth/me.
 *
 * user():  undefined = verifica in corso · null = nessuno collegato · AuthUser = collegato
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly base = '/api/v1/auth';

  private readonly state = signal<AuthUser | null | undefined>(undefined);

  readonly user = this.state.asReadonly();
  readonly ready = computed(() => this.state() !== undefined);
  readonly isLoggedIn = computed(() => !!this.state());
  readonly displayName = computed(() => {
    const user = this.state();
    return user ? (user.displayName ?? user.UserName) : '';
  });

  constructor() {
    this.refresh();
  }

  /** Rilegge l'utente dal backend (401 o errore di rete → nessuno collegato). */
  refresh(): void {
    this.http.get<AuthUser>(`${this.base}/me`).subscribe({
      next: (user) => this.state.set(user),
      error: () => this.state.set(null),
    });
  }

  /**
   * Il login OAuth è una NAVIGAZIONE, non una chiamata HTTP: il browser deve andare su Twitch,
   * mostrare la pagina di consenso e tornare indietro. Al ritorno l'app si ricarica e /me risponde 200.
   */
  loginUrl(returnUrl: string = this.router.url): string {
    // Si toglie un eventuale ?login=failed lasciato da un tentativo precedente.
    const tree = this.router.parseUrl(returnUrl);
    delete tree.queryParams['login'];
    const target = this.router.serializeUrl(tree);
    return `${this.base}/login/twitch?returnUrl=${encodeURIComponent(target)}`;
  }

  login(returnUrl?: string): void {
    this.document.location.assign(this.loginUrl(returnUrl));
  }

  logout(): void {
    this.http.post<void>(`${this.base}/logout`, null).subscribe({
      next: () => this.state.set(null),
      error: () => this.state.set(null),
    });
  }

  /** Il backend ha risposto 401 a una richiesta protetta: la sessione non è più valida. */
  sessionExpired(): void {
    this.state.set(null);
  }
}
