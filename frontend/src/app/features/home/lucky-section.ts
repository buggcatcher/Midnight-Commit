import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { tap } from 'rxjs';
import { errorOf } from '../../core/api/api-error';
import { GamesApi } from '../../core/api/games-api.service';
import { FALLBACK_IMAGE, ImgFallback } from '../../shared/ui/img-fallback';
import { RatingBadge } from '../../shared/ui/rating-badge';

@Component({
  selector: 'app-lucky-section',
  imports: [DatePipe, RouterLink, ImgFallback, RatingBadge],
  template: `
    <section class="lucky" aria-labelledby="lucky-title" [attr.aria-busy]="loading()">
      @if (game(); as g) {
        @if (g.backgroundUrl && !artBroken()) {
          <img class="lucky__art" [src]="g.backgroundUrl" alt="" (error)="artBroken.set(true)" />
        } @else if (g.coverUrl) {
          <div class="lucky__blur" [style.background-image]="'url(' + g.coverUrl + ')'"></div>
        }
        <div class="lucky__shade"></div>

        <div class="lucky__content" [class.is-loading]="loading()">
          <img class="lucky__cover" appFallback [src]="g.coverUrl ?? fallback" [alt]="'Copertina di ' + g.name" />
          <div class="lucky__text">
            <p class="lucky__eyebrow">Random · un gioco a caso</p>
            <h2 id="lucky-title" class="lucky__title" aria-live="polite">{{ g.name }}</h2>
            <p class="lucky__meta">
              @if (g.releaseDate) {
                <span>{{ g.releaseDate | date: 'yyyy' }}</span>
              }
              @for (genre of g.genres.slice(0, 3); track genre) {
                <span class="chip">{{ genre }}</span>
              }
              <app-rating-badge [value]="g.rating" />
            </p>
            @if (g.summary) {
              <p class="lucky__summary">{{ g.summary }}</p>
            }
            <div class="lucky__actions">
              <button type="button" class="btn btn--primary" (click)="next()" [disabled]="loading()">
                <span class="lucky__dice" aria-hidden="true">⚄</span>
                {{ loading() ? 'Cerco…' : "I'm feeling lucky" }}
              </button>
              <a class="btn" [routerLink]="['/games', g.id]">Scopri di più</a>
            </div>
          </div>
        </div>
      } @else if (errorOf(random); as message) {
        <div class="lucky__content lucky__content--empty">
          <p class="state state--error" role="alert">{{ message }}</p>
          <button type="button" class="btn" (click)="next()">Riprova</button>
        </div>
      } @else {
        <div class="lucky__skeleton skeleton" aria-hidden="true"></div>
      }
    </section>
  `,
  styles: `
    .lucky {
      position: relative;
      min-height: 320px;
      margin-top: 1rem;
      border-radius: var(--radius);
      overflow: hidden;
      background: var(--surface);
      box-shadow: var(--shadow);
      isolation: isolate;
    }
    .lucky__art,
    .lucky__blur,
    .lucky__shade {
      position: absolute;
      inset: 0;
      z-index: -1;
    }
    .lucky__art {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
    .lucky__blur {
      inset: -40px;
      background-size: cover;
      background-position: center;
      filter: blur(28px) brightness(0.45) saturate(1.3);
    }
    /* Leggibilità del testo sopra un'immagine nitida: scurisce soprattutto a sinistra e in basso */
    .lucky__shade {
      background:
        linear-gradient(90deg, rgb(14 20 27 / 92%) 0%, rgb(14 20 27 / 70%) 45%, rgb(14 20 27 / 25%) 100%),
        linear-gradient(0deg, rgb(14 20 27 / 80%) 0%, transparent 60%);
    }
    .lucky__content {
      display: flex;
      flex-direction: column;
      gap: 1.25rem;
      padding: 1.5rem;
      transition: opacity 0.2s ease;
    }
    .lucky__content.is-loading {
      opacity: 0.6;
    }
    .lucky__content--empty {
      align-items: flex-start;
      justify-content: center;
      min-height: 320px;
    }
    .lucky__cover {
      width: 140px;
      aspect-ratio: 3 / 4;
      object-fit: cover;
      border-radius: var(--radius-sm);
      box-shadow: var(--shadow);
    }
    .lucky__text {
      display: grid;
      gap: 0.6rem;
      max-width: 60ch;
    }
    .lucky__eyebrow {
      margin: 0;
      color: var(--accent);
      font-size: 0.8rem;
      font-weight: 700;
      text-transform: uppercase;
      letter-spacing: 0.08em;
    }
    .lucky__title {
      margin: 0;
      font-size: clamp(1.5rem, 3.5vw, 2.4rem);
    }
    .lucky__meta {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.5rem;
      margin: 0;
      color: var(--text-muted);
    }
    .lucky__summary {
      margin: 0;
      color: var(--text);
      display: -webkit-box;
      -webkit-line-clamp: 3;
      -webkit-box-orient: vertical;
      overflow: hidden;
    }
    .lucky__actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      margin-top: 0.5rem;
    }
    .lucky__dice {
      font-size: 1.2rem;
      line-height: 1;
      margin-right: 0.35rem;
    }
    button:disabled .lucky__dice {
      display: inline-block;
      animation: roll 0.6s linear infinite;
    }
    @keyframes roll {
      to { transform: rotate(360deg); }
    }
    @media (prefers-reduced-motion: reduce) {
      button:disabled .lucky__dice { animation: none; }
      .lucky__content { transition: none; }
    }
    .lucky__skeleton {
      min-height: 320px;
    }
    @media (min-width: 700px) {
      .lucky__content {
        flex-direction: row;
        align-items: flex-end;
        padding: 2.5rem;
      }
      .lucky__cover {
        width: 180px;
      }
    }
  `,
})
export class LuckySection {
  private readonly api = inject(GamesApi);

  protected readonly random = rxResource({
    stream: () => this.api.random(this.shownId).pipe(tap((g) => (this.shownId = g.id))),
  });

  private shownId: number | undefined;

  protected readonly game = computed(() => (this.random.hasValue() ? this.random.value() : null));
  protected readonly loading = computed(() => this.random.isLoading());

  protected readonly artBroken = linkedSignal({ source: () => this.game()?.id, computation: () => false });

  protected readonly errorOf = errorOf;
  protected readonly fallback = FALLBACK_IMAGE;

  protected next(): void {
    this.random.reload();
  }
}