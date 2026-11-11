import { Component, inject, linkedSignal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter, map } from 'rxjs';

@Component({
  selector: 'app-site-header',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <header class="header">
      <div class="container header__inner">
        <a routerLink="/" class="brand" aria-label="MidnightCommit, vai allo store">
          <span class="brand__mark" aria-hidden="true">◆</span> MidnightCommit
        </a>

        <nav class="nav" aria-label="Principale">
          <a routerLink="/" routerLinkActive="is-active" [routerLinkActiveOptions]="{ exact: true }">Store</a>
          <a routerLink="/games" routerLinkActive="is-active">Catalogo</a>
        </nav>

        <button type="button" class="user-access" aria-label="Accedi">
          <span class="user-access__icon" aria-hidden="true">♙</span>
          <span>Accedi</span>
        </button>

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
      grid-template-columns: auto 1fr auto;
      grid-template-areas: 'brand nav user' 'search search search';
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
    .brand__mark {
      color: var(--accent);
    }
    .nav {
      grid-area: nav;
      display: flex;
      gap: 1.25rem;
      justify-self: end;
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
      grid-area: user;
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
    @media (min-width: 760px) {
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

  protected submit(event: Event): void {
    event.preventDefault();
    const search = this.term().trim();
    this.router.navigate(['/games'], { queryParams: { search: search || null } });
  }
}
