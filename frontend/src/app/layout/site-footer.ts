import { Component } from '@angular/core';

@Component({
  selector: 'app-site-footer',
  template: `
    <footer class="footer">
      <div class="container">
        <p>
          Dati e immagini dei giochi forniti da
          <a href="https://www.igdb.com" target="_blank" rel="noopener">IGDB.com</a>.
          MidnightCommit è un progetto didattico.
        </p>
      </div>
    </footer>
  `,
  styles: `
    .footer {
      margin-top: 3rem;
      padding-block: 1.5rem;
      border-top: 1px solid var(--border);
      color: var(--text-muted);
      font-size: 0.85rem;
    }
  `,
})
export class SiteFooter {}
