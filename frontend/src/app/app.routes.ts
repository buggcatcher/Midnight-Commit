import { Routes } from '@angular/router';

// Ogni pagina è caricata in modo lazy (loadComponent): il bundle iniziale resta piccolo
// e il codice di una pagina viene scaricato solo quando l'utente la visita.
export const routes: Routes = [
  {
    path: '',
    title: 'MidnightCommit · Store',
    loadComponent: () => import('./features/home/home.page').then((m) => m.HomePage),
  },
  {
    path: 'games',
    title: 'MidnightCommit · Catalogo',
    loadComponent: () => import('./features/catalog/catalog.page').then((m) => m.CatalogPage),
  },
  {
    path: 'games/:id',
    title: 'MidnightCommit · Gioco',
    loadComponent: () =>
      import('./features/game-detail/game-detail.page').then((m) => m.GameDetailPage),
  },
  {
    path: 'favorites',
    title: 'MidnightCommit · Preferiti',
    loadComponent: () => import('./features/favorites/favorites.page').then((m) => m.FavoritesPage),
  },
  {
    path: '**',
    title: 'MidnightCommit · Pagina non trovata',
    loadComponent: () => import('./features/not-found.page').then((m) => m.NotFoundPage),
  },
];
