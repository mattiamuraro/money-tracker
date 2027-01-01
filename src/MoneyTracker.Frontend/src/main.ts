import { bootstrapApplication } from '@angular/platform-browser';
import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { App } from './app/app';
import { routes } from './app/app.routes';
import { authInterceptor } from './app/auth/auth.interceptor.fn';
import { AuthService } from './app/auth/auth.service';
import { loadLanguage, provideI18n } from './app/i18n/i18n.providers';
import { detectLanguage } from './app/i18n/i18n.service';
import { languageInterceptor } from './app/i18n/language.interceptor';

loadLanguage(detectLanguage())
  // If the dictionary cannot be loaded the app still starts, falling back to English texts.
  .catch((err: unknown) => console.error(err))
  .then(() =>
    bootstrapApplication(App, {
      providers: [
        provideBrowserGlobalErrorListeners(),
        provideHttpClient(withXhr(), withInterceptors([languageInterceptor, authInterceptor])),
        provideRouter(routes),
        provideI18n(),
        // Before the first navigation: a session without "Remember me" may have to be ended.
        provideAppInitializer(() => inject(AuthService).restoreSession()),
      ],
    }),
  )
  .catch((err: unknown) => console.error(err));
