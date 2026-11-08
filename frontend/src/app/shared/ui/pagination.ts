import { Component, computed, input, output } from '@angular/core';

/** Paginazione accessibile: precedente / pagine vicine / successiva. */
@Component({
  selector: 'app-pagination',
  template: `
    @if (totalPages() > 1) {
      <nav class="pagination" aria-label="Paginazione">
        <button type="button" class="btn" [disabled]="page() <= 1" (click)="go(page() - 1)">
          ‹ <span class="label">Precedente</span>
        </button>

        @for (p of pages(); track p) {
          <button
            type="button"
            class="btn"
            [class.btn--primary]="p === page()"
            [attr.aria-current]="p === page() ? 'page' : null"
            (click)="go(p)"
          >
            {{ p }}
          </button>
        }

        <button type="button" class="btn" [disabled]="page() >= totalPages()" (click)="go(page() + 1)">
          <span class="label">Successiva</span> ›
        </button>
      </nav>
    }
  `,
  styles: `
    .pagination {
      display: flex;
      flex-wrap: wrap;
      justify-content: center;
      gap: 0.4rem;
      margin-top: 2rem;
    }
    .btn { min-width: 2.6rem; }
    .label { display: none; }
    @media (min-width: 600px) {
      .label { display: inline; }
    }
  `,
})
export class Pagination {
  readonly page = input.required<number>();
  readonly totalPages = input.required<number>();
  /** Numero di pagine mostrate attorno a quella corrente. */
  readonly window = input(2);
  readonly pageChange = output<number>();

  protected readonly pages = computed(() => {
    const start = Math.max(1, this.page() - this.window());
    const end = Math.min(this.totalPages(), this.page() + this.window());
    return Array.from({ length: end - start + 1 }, (_, i) => start + i);
  });

  protected go(page: number): void {
    if (page >= 1 && page <= this.totalPages() && page !== this.page()) {
      this.pageChange.emit(page);
    }
  }
}
