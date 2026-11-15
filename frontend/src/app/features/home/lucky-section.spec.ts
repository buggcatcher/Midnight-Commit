import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LuckySection } from './lucky-section';

const game = (id: number, backgroundUrl: string | null = 'https://img/bg.jpg') => ({
  id, name: `Gioco ${id}`, slug: null, summary: 'Trama', storyline: null, coverUrl: 'https://img/c.jpg',
  backgroundUrl, releaseDate: '2020-05-01', rating: 88, ratingCount: 100, criticRating: null,
  genres: ['RPG'], themes: [], gameModes: [], platforms: [], developers: [], publishers: [],
  screenshots: [], videos: [], websites: [], similarGames: [], igdbUrl: null,
});

describe('LuckySection', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it("mostra un gioco a caso e con \"I'm feeling lucky\" ne chiede un altro, escludendo quello attuale", async () => {
    const fixture = TestBed.createComponent(LuckySection);
    TestBed.tick(); // avvia la risorsa (whenStable aspetterebbe la richiesta ancora aperta)
    http.expectOne((r) => r.url === '/api/v1/games/random' && !r.params.has('exclude')).flush(game(7));
    await fixture.whenStable();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('h2')?.textContent).toContain('Gioco 7');
    expect(el.querySelector('.lucky__art')).not.toBeNull();

    (el.querySelector('button') as HTMLButtonElement).click();
    TestBed.tick();
    fixture.detectChanges();
    const req = http.expectOne((r) => r.url === '/api/v1/games/random');
    expect(req.request.params.get('exclude')).toBe('7');
    expect(el.querySelector('h2')?.textContent).toContain('Gioco 7'); // resta visibile mentre carica

    req.flush(game(9, null));
    await fixture.whenStable();
    expect(el.querySelector('h2')?.textContent).toContain('Gioco 9');
    expect(el.querySelector('.lucky__art')).toBeNull();      // nessun artwork…
    expect(el.querySelector('.lucky__blur')).not.toBeNull(); // …quindi copertina sfocata
  });
});