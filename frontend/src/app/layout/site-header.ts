import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { FavoritesStore } from '../core/favorites/favorites.store';

@Component({
  selector: 'app-site-header',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <header class="header">
      <div class="container header__inner">
        <a routerLink="/" class="brand" aria-label="MidnightCommit, vai a Explore">
          <!-- Sorgente 192×192, mostrata a 32×32 CSS: resta nitida anche sugli schermi ad alta densità -->
          <img class="brand__mark" src="/android-chrome-192x192.png" width="32" height="32" alt="" />
          MidnightCommit
        </a>

        <nav class="nav" aria-label="Principale">
          <a routerLink="/" routerLinkActive="is-active" [routerLinkActiveOptions]="{ exact: true }">Explore</a>
          <a routerLink="/games" routerLinkActive="is-active">Catalogo</a>
          @if (auth.isLoggedIn()) {
            <a routerLink="/favorites" routerLinkActive="is-active">
              Preferiti
              @if (favorites.count() > 0) {
                <span class="nav__count" [attr.aria-label]="favorites.count() + ' giochi'">{{ favorites.count() }}</span>
              }
            </a>
          }
        </nav>

        <div class="user">
          @if (!auth.ready()) {
            <span class="user-access user-access--placeholder" aria-hidden="true"></span>
          } @else if (auth.user(); as user) {
            <span class="user__identity" [title]="'Collegato come ' + auth.displayName()">
              @if (user.avatarUrl && !avatarBroken()) {
                <img class="user__avatar" [src]="user.avatarUrl" width="28" height="28" alt="" (error)="avatarBroken.set(true)" />
              } @else {
                <span class="user__avatar user__avatar--initial" aria-hidden="true">{{ initial() }}</span>
              }
              <span class="user__name">{{ auth.displayName() }}</span>
            </span>
            <button type="button" class="user-access" (click)="auth.logout()">Esci</button>
          } @else {
            <!-- Link e non fetch: il login con Twitch è una navigazione verso id.twitch.tv -->
            <a class="user-access" [href]="auth.loginUrl(currentUrl())">
              <span class="user-access__icon" aria-hidden="true">♙</span>
              <span>Accedi<span class="user-access__via"> con Twitch</span></span>
            </a>
          }
        </div>

        <form class="search" role="search" (submit)="submit($event)">
          <label class="visually-hidden" for="site-search">Cerca un gioco</label>
          <input
            id="site-search"
            type="search"
            placeholder="Cerca un gioco…"
            maxlength="100"
            autocomplete="off"
            [value]="term()"
            (input)="term.set($any($event.target).value)"
          />
          <button type="submit" class="btn btn--primary">Cerca</button>
        </form>
      </div>
      @if (notice(); as message) {
        <div class="notice" role="alert">
          <div class="container notice__inner">
            <span>{{ message }}</span>
            <button type="button" class="notice__close" aria-label="Chiudi avviso" (click)="dismissNotice()">✕</button>
          </div>
        </div>
      }
    </header>
  `,
  styles: `
    .header {
      position: sticky;
      top: 0;
      z-index: 10;
      background: color-mix(in srgb, var(--bg-elevated) 92%, transparent);
      backdrop-filter: blur(8px);
      border-bottom: 1px solid var(--border);
    }
    .header__inner {
      display: grid;
      /* Mobile: marchio e utente in alto, poi i link, poi la ricerca. */
      grid-template-columns: auto 1fr;
      grid-template-areas: 'brand user' 'nav nav' 'search search';
      align-items: center;
      gap: 0.75rem 1.5rem;
      padding-block: 0.75rem;
    }
    .brand {
      grid-area: brand;
      font-weight: 800;
      font-size: 1.25rem;
      letter-spacing: 0.02em;
      color: var(--text);
      text-decoration: none;
    }
    .brand {
      display: inline-flex;
      align-items: center;
      gap: 0.55rem;
    }
    .brand__mark {
      width: 32px;
      height: 32px;
      flex-shrink: 0;
      border-radius: 6px;
    }
    .nav__count {
      display: inline-grid;
      place-items: center;
      min-width: 1.4em;
      margin-left: 0.3rem;
      padding: 0 0.35em;
      border-radius: 999px;
      background: var(--accent);
      color: var(--bg);
      font-size: 0.72rem;
      letter-spacing: 0;
    }
    .user {
      grid-area: user;
      display: inline-flex;
      align-items: center;
      gap: 0.6rem;
      justify-self: end;
      min-width: 0;
    }
    .user__identity {
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      min-width: 0;
      font-weight: 600;
    }
    .user__avatar {
      width: 28px;
      height: 28px;
      flex-shrink: 0;
      border-radius: 50%;
      object-fit: cover;
    }
    .user__avatar--initial {
      display: inline-grid;
      place-items: center;
      background: var(--surface-hover);
      font-size: 0.85rem;
    }
    .user__name {
      max-width: 10rem;
      overflow: hidden;
      white-space: nowrap;
      text-overflow: ellipsis;
    }
    .user-access--placeholder {
      width: 9rem;
      height: 2.2rem;
      border-color: transparent;
      background: var(--surface);
    }
    .notice {
      background: color-mix(in srgb, var(--danger) 22%, var(--bg-elevated));
      border-top: 1px solid var(--danger);
      font-size: 0.9rem;
    }
    .notice__inner {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      padding-block: 0.5rem;
    }
    .notice__close {
      border: 0;
      background: none;
      color: inherit;
      font: inherit;
      cursor: pointer;
    }
    @media (max-width: 480px) {
      .user__name,
      .user-access__via {
        display: none;
      }
    }
    .nav {
      grid-area: nav;
      display: flex;
      flex-wrap: wrap;
      gap: 0.25rem 1.25rem;
    }
    .nav a {
      color: var(--text-muted);
      text-decoration: none;
      font-weight: 600;
      text-transform: uppercase;
      font-size: 0.85rem;
      letter-spacing: 0.06em;
      padding-block: 0.25rem;
      border-bottom: 2px solid transparent;
    }
    .nav a:hover,
    .nav a.is-active {
      color: var(--text);
      border-color: var(--accent);
    }
    .user-access {
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      justify-self: end;
      border: 1px solid var(--border);
      border-radius: 999px;
      padding: 0.45rem 0.8rem;
      color: var(--text);
      background: var(--bg-elevated);
      font: inherit;
      font-weight: 600;
      text-decoration: none;
      white-space: nowrap;
      cursor: pointer;
      transition: border-color 0.2s ease, color 0.2s ease, background 0.2s ease;
    }
    .user-access:hover,
    .user-access:focus-visible {
      border-color: var(--accent);
      color: var(--accent);
      background: color-mix(in srgb, var(--accent) 10%, var(--bg-elevated));
    }
    .user-access__icon {
      font-size: 1.1rem;
      line-height: 1;
    }
    .search {
      grid-area: search;
      display: flex;
      gap: 0.5rem;
    }
    .search input {
      flex: 1;
      min-width: 0;
    }
    /* Tablet: marchio, link e utente su una riga; la ricerca sotto. */
    @media (min-width: 600px) {
      .header__inner {
        grid-template-columns: auto 1fr auto;
        grid-template-areas: 'brand nav user' 'search search search';
      }
      .nav {
        flex-wrap: nowrap;
      }
    }
    /* Desktop: tutto su una riga. */
    @media (min-width: 1100px) {
      .header__inner {
        grid-template-columns: auto auto 1fr auto;
        grid-template-areas: 'brand nav search user';
      }
      .nav {
        justify-self: start;
      }
      .search {
        justify-self: end;
        width: min(100%, 26rem);
      }
    }
  `,
})
export class SiteHeader {
  private readonly router = inject(Router);

  /** Ricerca presente nell'URL corrente (?search=...), aggiornata a ogni navigazione. */
  private readonly urlSearch = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => this.router.parseUrl(this.router.url).queryParams['search'] ?? ''),
    ),
    { initialValue: '' },
  );

  /** Il campo resta modificabile ma si riallinea all'URL (es. dopo "Azzera filtri"). */
  protected readonly term = linkedSignal(() => this.urlSearch());

  protected readonly auth = inject(AuthService);
  protected readonly favorites = inject(FavoritesStore);
  protected readonly avatarBroken = signal(false);
  protected readonly initial = computed(() => this.auth.displayName().charAt(0).toUpperCase() || '?');

  /** URL corrente: dopo il login con Twitch si torna qui. */
  protected readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: '/' },
  );

  /** ?login=failed: il backend rimanda qui se il login con Twitch fallisce o viene annullato. */
  private readonly loginFailed = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => this.router.parseUrl(this.router.url).queryParams['login'] === 'failed'),
    ),
    { initialValue: false },
  );

  protected readonly notice = computed(() => {
    if (this.loginFailed()) {
      return 'Accesso con Twitch non riuscito o annullato. Riprova.';
    }
    return this.favorites.error();
  });

  protected dismissNotice(): void {
    this.favorites.error.set(null);
    if (this.loginFailed()) {
      this.router.navigate([], { queryParams: { login: null }, queryParamsHandling: 'merge', replaceUrl: true });
    }
  }

  protected submit(event: Event): void {
    event.preventDefault();
    const search = this.term().trim();
    this.router.navigate(['/games'], { queryParams: { search: search || null } });
  }
}
