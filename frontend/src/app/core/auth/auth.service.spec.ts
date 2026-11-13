import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('è "in verifica" finché /me non risponde, poi collegato', () => {
    expect(auth.ready()).toBe(false);

    http.expectOne('/api/v1/auth/me').flush({ id: 7, username: 'dev', displayName: 'Dev', avatarUrl: null, email: null });

    expect(auth.ready()).toBe(true);
    expect(auth.isLoggedIn()).toBe(true);
    expect(auth.displayName()).toBe('Dev');
  });

  it('con 401 nessuno è collegato', () => {
    http.expectOne('/api/v1/auth/me').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.ready()).toBe(true);
    expect(auth.user()).toBeNull();
  });

  it('il link di login torna alla pagina corrente senza ?login=failed', () => {
    http.expectOne('/api/v1/auth/me').flush(null, { status: 401, statusText: 'Unauthorized' });

    const url = auth.loginUrl('/games?search=zelda&login=failed');

    expect(url).toBe('/api/v1/auth/login/twitch?returnUrl=' + encodeURIComponent('/games?search=zelda'));
  });

  it('logout chiama POST /logout e azzera l\'utente', () => {
    http.expectOne('/api/v1/auth/me').flush({ id: 7, username: 'dev', displayName: null, avatarUrl: null, email: null });

    auth.logout();
    const req = http.expectOne('/api/v1/auth/logout');
    expect(req.request.method).toBe('POST');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(auth.isLoggedIn()).toBe(false);
  });
});
