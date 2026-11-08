import { Component, computed, input } from '@angular/core';

/** Voto 0-100 con colore semantico (verde ≥ 75, giallo ≥ 50, rosso altrimenti). */
@Component({
  selector: 'app-rating-badge',
  template: `
    @if (value() !== null) {
      <span [class]="'badge badge--' + tone()" [attr.aria-label]="'Voto ' + value() + ' su 100'">
        {{ value() }}
      </span>
    }
  `,
  styles: `
    .badge {
      display: inline-grid;
      place-items: center;
      min-width: 2.2em;
      padding: 0.1em 0.4em;
      border-radius: var(--radius-sm);
      font-weight: 800;
      font-size: 0.85rem;
      color: #fff;
    }
    .badge--good { background: var(--success); }
    .badge--mixed { background: var(--warning); color: #111; }
    .badge--bad { background: var(--danger); }
  `,
})
export class RatingBadge {
  readonly value = input<number | null>(null);

  protected readonly tone = computed(() => {
    const v = this.value() ?? 0;
    return v >= 75 ? 'good' : v >= 50 ? 'mixed' : 'bad';
  });
}
