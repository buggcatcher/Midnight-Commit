import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef, Injector, runInInjectionContext } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { TestBed } from '@angular/core/testing';
import { errorOf, valueOr } from './api-error';
import { GamesApi } from './games-api.service';

// Verifica l'integrazione reale: HttpClient → rxResource → helper usati nei template.
describe('rxResource + api-error helpers', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
  });

  function createResource() {
    const api = TestBed.inject(GamesApi);
    return runInInjectionContext(TestBed.inject(Injector), () =>
      rxResource({ stream: () => api.list('popular', 3) }),
    );
  }

  it('mostra il detail dei Problem Details quando il backend risponde 503', async () => {
    const resource = createResource();
    TestBed.inject(ApplicationRef).tick();

    TestBed.inject(HttpTestingController)
      .expectOne('/api/v1/games/lists/popular?limit=3')
      .flush(
        { title: 'Catalogo temporaneamente non disponibile', detail: 'IGDB non è raggiungibile.' },
        { status: 503, statusText: 'Service Unavailable' },
      );
    await TestBed.inject(ApplicationRef).whenStable();

    expect(resource.status()).toBe('error');
    expect(errorOf(resource)).toBe('IGDB non è raggiungibile.');
    expect(valueOr(resource, [])).toEqual([]);
  });

  it('restituisce il valore quando la richiesta va a buon fine', async () => {
    const resource = createResource();
    TestBed.inject(ApplicationRef).tick();

    TestBed.inject(HttpTestingController)
      .expectOne('/api/v1/games/lists/popular?limit=3')
      .flush([{ id: 1, name: 'A' }]);
    await TestBed.inject(ApplicationRef).whenStable();

    expect(errorOf(resource)).toBeNull();
    expect(valueOr(resource, []).map((g) => g.id)).toEqual([1]);
  });
});
