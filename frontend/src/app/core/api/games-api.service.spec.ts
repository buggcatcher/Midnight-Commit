import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { GamesApi } from './games-api.service';

describe('GamesApi', () => {
  let api: GamesApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(GamesApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('invia solo i parametri valorizzati della ricerca', () => {
    api.search({ search: 'zelda', genre: 12, platform: null, sort: 'rating', page: 2, pageSize: 24 }).subscribe();

    const req = http.expectOne((r) => r.url === '/api/v1/games');
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('search')).toBe('zelda');
    expect(req.request.params.get('genre')).toBe('12');
    expect(req.request.params.has('platform')).toBe(false);
    expect(req.request.params.get('page')).toBe('2');
    req.flush({ items: [], page: 2, pageSize: 24, totalCount: 0, totalPages: 0 });
  });

  it('chiede una lista curata con il limite', () => {
    api.list('top-rated', 6).subscribe();

    const req = http.expectOne((r) => r.url === '/api/v1/games/lists/top-rated');
    expect(req.request.params.get('limit')).toBe('6');
    req.flush([]);
  });

  it('chiede il dettaglio di un gioco per id', () => {
    let name: string | undefined;
    api.getById(1942).subscribe((g) => (name = g.name));

    http.expectOne('/api/v1/games/1942').flush({ id: 1942, name: 'The Witcher 3' });
    expect(name).toBe('The Witcher 3');
  });
});
