import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService, LoginFailureReason, RegisterFailureReason } from '../../auth/auth.service';
import { I18nService } from '../../i18n/i18n.service';
import { LanguageSwitcherComponent } from '../../i18n/language-switcher.component';
import { TranslatePipe } from '../../i18n/translate.pipe';
import { TranslationKey } from '../../i18n/translations/en';
import { getApiErrorMessage } from '../../shared/utils/api-error';

/** The last choice of the "Remember me" box, offered again at the next sign-in. */
const REMEMBER_ME_STORAGE_KEY = 'money-tracker.remember-me';

function readRememberMePreference(): boolean {
  try {
    return localStorage.getItem(REMEMBER_ME_STORAGE_KEY) === '1';
  } catch {
    return false;
  }
}

function saveRememberMePreference(rememberMe: boolean): void {
  try {
    localStorage.setItem(REMEMBER_ME_STORAGE_KEY, rememberMe ? '1' : '0');
  } catch {
    // ignore
  }
}

const failureMessages: Record<LoginFailureReason | RegisterFailureReason, TranslationKey> = {
  invalidCredentials: 'login.errorInvalidCredentials',
  rateLimited: 'login.errorRateLimited',
  unreachable: 'errors.unreachable',
  usernameTaken: 'login.errorUsernameTaken',
  registrationDisabled: 'login.errorRegistrationDisabled',
  invalidInput: 'login.errorInvalidInput',
  failed: 'login.errorFailed',
};

@Component({
  selector: 'app-login-page',
  templateUrl: './login-page.component.html',
  standalone: true,
  imports: [FormsModule, TranslatePipe, LanguageSwitcherComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginPageComponent {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nService);

  readonly username = signal('');
  readonly password = signal('');
  readonly confirmPassword = signal('');
  readonly showPassword = signal(false);
  readonly rememberMe = signal(readRememberMePreference());
  readonly isLoading = signal(false);
  readonly errorMessage = signal('');
  readonly isSignUpMode = signal(false);
  readonly allowRegistration = signal(false);

  constructor() {
    void this.authService.getConfig().then((config) => {
      this.allowRegistration.set(config.allowRegistration);
    });
  }

  toggleMode(): void {
    this.isSignUpMode.update((v) => !v);
    this.errorMessage.set('');
    this.confirmPassword.set('');
  }

  async onSubmit(): Promise<void> {
    if (this.isLoading()) return;
    this.errorMessage.set('');

    if (this.isSignUpMode() && this.password() !== this.confirmPassword()) {
      this.errorMessage.set(this.i18n.t('login.errorPasswordsMismatch'));
      return;
    }

    this.isLoading.set(true);
    try {
      const rememberMe = this.rememberMe();
      const result = this.isSignUpMode()
        ? await this.authService.register(this.username().trim(), this.password(), rememberMe)
        : await this.authService.login(this.username().trim(), this.password(), rememberMe);

      if (result.success) {
        saveRememberMePreference(rememberMe);
        void this.router.navigate(['/']);
        return;
      }

      const fallback = this.i18n.t(failureMessages[result.reason]);
      // Server validation messages (e.g. password rules) are more useful than the generic text.
      this.errorMessage.set(
        result.reason === 'invalidInput' || result.reason === 'failed'
          ? getApiErrorMessage(result.error, fallback)
          : fallback,
      );
    } finally {
      this.isLoading.set(false);
    }
  }
}
