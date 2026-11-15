import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found-page',
  imports: [RouterLink],
  template: `
    <div class="container page">
      <div class="state">
        <h1>404</h1>
        <p>La pagina che cerchi non esiste.</p>
        <a class="btn btn--primary" routerLink="/">Torna ad Explore</a>
      </div>
    </div>
  `,
})
export class NotFoundPage {}
