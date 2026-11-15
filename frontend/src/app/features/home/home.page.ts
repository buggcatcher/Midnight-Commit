import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { errorOf, valueOr } from '../../core/api/api-error';
import { GamesApi } from '../../core/api/games-api.service';
import { GameSummary } from '../../core/models/game.models';
import { GameShelf } from '../../shared/ui/game-shelf';
import { FALLBACK_IMAGE, ImgFallback } from '../../shared/ui/img-fallback';
import { RatingBadge } from '../../shared/ui/rating-badge';
import { LuckySection } from './lucky-section';

@Component({
  selector: 'app-home-page',
  imports: [GameShelf, RatingBadge, RouterLink, ImgFallback, LuckySection],
  templateUrl: './home.page.html',
  styleUrl: './home.page.css',
})
export class HomePage {
  private readonly api = inject(GamesApi);

  // rxResource: stato asincrono (loading / errore / valore) esposto come signal.
  // Le quattro liste partono in parallelo; il backend le mette in cache.
  protected readonly popular = rxResource({ stream: () => this.api.list('popular', 13) });
  protected readonly upcoming = rxResource({ stream: () => this.api.list('upcoming', 12) });
  protected readonly newReleases = rxResource({ stream: () => this.api.list('new-releases', 12) });
  protected readonly topRated = rxResource({ stream: () => this.api.list('top-rated', 12) });

  /** Il primo dei popolari diventa il gioco in evidenza; gli altri vanno nello scaffale. */
  protected readonly featured = computed<GameSummary | null>(() => valueOr(this.popular, [])[0] ?? null);
  protected readonly popularRest = computed(() => valueOr(this.popular, []).slice(1));

  protected readonly valueOr = valueOr;
  protected readonly errorOf = errorOf;
  protected readonly fallback = FALLBACK_IMAGE;
}