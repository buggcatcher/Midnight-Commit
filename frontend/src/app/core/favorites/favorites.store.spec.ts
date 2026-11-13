import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { FavoritesStore } from './favorites.store';

describe('FavoritesStore', () => {
  let store: FavoritesStore;
  let http: HttpTestingController;

  /** Avvia i servizi con un utente collegato e gli id 10 e 20 già nei preferiti. */
  function loggedInWith(ids: number[]): void {
    TestBed.inject(AuthService);
    store = TestBed.inject(FavoritesStore);
    http.expectOne('/api/v1/auth/me').flush({ id: 1, username: 'dev', displayName: 'Dev', avatarUrl: null, email: null });
    TestBed.tick(); // esegue l'effect che reagisce al login
    http.expectOne('/api/v1/favorites/ids').flush(ids);
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('carica gli id dopo il login', () => {
    loggedInWith([10, 20]);

    expect(store.loaded()).toBe(true);
    expect(store.count()).toBe(2);
    expect(store.has(10)).toBe(true);
    expect(store.has(30)).toBe(false);
  });

  it('aggiunge subito (ottimistico) e conferma con PUT', () => {
    loggedInWith([]);

    store.toggle(30);
    expect(store.has(30)).toBe(true);
    expect(store.isBusy(30)).toBe(true);

    const req = http.expectOne('/api/v1/favorites/30');
    expect(req.request.method).toBe('PUT');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(store.has(30)).toBe(true);
    expect(store.isBusy(30)).toBe(false);
  });

  it('annulla la rimozione se il server risponde con errore', () => {
    loggedInWith([10]);

    store.toggle(10);
    expect(store.has(10)).toBe(false);

    const req = http.expectOne('/api/v1/favorites/10');
    expect(req.request.method).toBe('DELETE');
    req.flush({ title: 'Errore' }, { status: 500, statusText: 'Server Error' });

    expect(store.has(10)).toBe(true);
    expect(store.error()).toBe('Errore');
  });

  it('con 401 considera la sessione scaduta', () => {
    loggedInWith([]);
    const auth = TestBed.inject(AuthService);

    store.toggle(5);
    http.expectOne('/api/v1/favorites/5').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.isLoggedIn()).toBe(false);
    expect(store.has(5)).toBe(false);
    expect(store.error()).toContain('sessione');
  });
});
