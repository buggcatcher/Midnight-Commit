import { Component, computed, inject, input, linkedSignal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { errorOf, valueOr } from '../../core/api/api-error';
import { GamesApi } from '../../core/api/games-api.service';
import { CATALOG_SORTS, CatalogQuery, CatalogSort } from '../../core/models/game.models';
import { GameCard } from '../../shared/ui/game-card';
import { Pagination } from '../../shared/ui/pagination';

const PAGE_SIZE = 24;

/**
 * Catalogo con ricerca, filtri e paginazione.
 * L'URL è la "fonte di verità" dello stato (es. /games?genre=12&sort=rating&page=2):
 * i filtri sono condivisibili, salvabili nei preferiti e il tasto "indietro" funziona.
 */
@Component({
  selector: 'app-catalog-page',
  imports: [GameCard, Pagination],
  templateUrl: './catalog.page.html',
  styleUrl: './catalog.page.css',
})
export class CatalogPage {
  private readonly api = inject(GamesApi);
  private readonly router = inject(Router);

  // Query string → input (grazie a withComponentInputBinding nel router).
  readonly search = input<string>();
  readonly genre = input<string>();
  readonly platform = input<string>();
  readonly sort = input<string>();
  readonly page = input<string>();

  protected readonly sorts = CATALOG_SORTS;

  protected readonly query = computed<CatalogQuery>(() => ({
    search: this.search()?.trim() || null,
    genre: toPositiveInt(this.genre()),
    platform: toPositiveInt(this.platform()),
    sort: toSort(this.sort()),
    page: toPositiveInt(this.page()) ?? 1,
    pageSize: PAGE_SIZE,
  }));

  protected readonly results = rxResource({
    params: () => this.query(),
    stream: ({ params }) => this.api.search(params),
  });

  protected readonly genres = rxResource({ stream: () => this.api.genres() });
  protected readonly platforms = rxResource({ stream: () => this.api.platforms() });

  /**
   * Testo nel campo di ricerca: modificabile dall'utente, ma si riallinea all'URL
   * ogni volta che la ricerca nell'URL cambia (linkedSignal).
   */
  protected readonly searchDraft = linkedSignal(() => this.query().search ?? '');

  protected readonly heading = computed(() => {
    const search = this.query().search;
    return search ? `Risultati per “${search}”` : 'Catalogo';
  });

  protected readonly valueOr = valueOr;
  protected readonly errorOf = errorOf;

  protected submitSearch(event: Event): void {
    event.preventDefault();
    this.update({ search: this.searchDraft().trim() || null });
  }

  protected selectGenre(value: string): void {
    this.update({ genre: value || null });
  }

  protected selectPlatform(value: string): void {
    this.update({ platform: value || null });
  }

  protected selectSort(value: string): void {
    this.update({ sort: value === 'popular' ? null : value });
  }

  protected goToPage(page: number): void {
    this.router.navigate([], { queryParams: { page: page === 1 ? null : page }, queryParamsHandling: 'merge' });
  }

  protected reset(): void {
    this.router.navigate([], { queryParams: {} });
  }

  /** Ogni cambio di filtro riparte dalla prima pagina. */
  private update(patch: Record<string, string | null>): void {
    this.router.navigate([], { queryParams: { ...patch, page: null }, queryParamsHandling: 'merge' });
  }
}

function toPositiveInt(value: string | undefined): number | null {
  const n = Number(value);
  return Number.isInteger(n) && n > 0 ? n : null;
}

function toSort(value: string | undefined): CatalogSort {
  return CATALOG_SORTS.some((s) => s.value === value) ? (value as CatalogSort) : 'popular';
}
