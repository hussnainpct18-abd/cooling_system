import { zodResolver } from '@hookform/resolvers/zod';
import { Eye, EyeOff, LogIn } from 'lucide-react';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Navigate, useNavigate, useSearchParams } from 'react-router';
import { isApiError } from '../../api/errors';
import { useAuth } from '../../auth/useAuth';
import { AccentButton } from '../../components/ui/GlassButton';
import { Field } from '../../components/ui/Field';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { DemoAccounts } from './DemoAccounts';
import { LoginBackdrop } from './LoginBackdrop';
import { loginSchema, type LoginForm } from './loginSchema';

/** Only allow returning to a path inside this app (never ?returnTo=https://evil.example). */
function safeReturnTo(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/';
}

export function LoginPage({
  showDemoAccounts = import.meta.env.DEV,
  showBackdrop = true,
}: {
  showDemoAccounts?: boolean;
  showBackdrop?: boolean;
}) {
  const { login, isAuthenticated } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const returnTo = safeReturnTo(params.get('returnTo'));
  const [showPassword, setShowPassword] = useState(false);
  const [serverError, setServerError] = useState<{ message: string; reference?: string } | null>(null);

  const {
    register,
    handleSubmit,
    setValue,
    setFocus,
    formState: { errors, isSubmitting },
  } = useForm<LoginForm>({
    resolver: zodResolver(loginSchema),
    defaultValues: { username: '', password: '' },
  });

  if (isAuthenticated) return <Navigate to={returnTo} replace />;

  const onSubmit = handleSubmit(async (values) => {
    setServerError(null);
    try {
      await login(values.username, values.password);
      navigate(returnTo, { replace: true });
    } catch (error) {
      setServerError({
        message: isApiError(error) ? error.userMessage : 'Sign-in failed. Please try again.',
        reference: isApiError(error) ? error.correlationId : undefined,
      });
      setFocus('password');
    }
  });

  return (
    <div className="relative flex min-h-full items-center justify-center overflow-hidden p-4">
      {showBackdrop && <LoginBackdrop />}
      <div className="relative z-10 grid w-full max-w-5xl items-center gap-10 md:grid-cols-[1fr_420px]">
        <div className="hidden md:block">
          <p className="label-caps text-sm text-accent">ColdWatch · Storage &amp; weather alerts</p>
          <h1 className="label-caps mt-3 text-6xl font-bold leading-[0.95]">
            Stay ahead
            <br />
            of the heat
          </h1>
          <p className="mt-4 max-w-sm text-muted">
            Live weather for every storage site, so cold rooms are ready before the temperature outside
            climbs.
          </p>
        </div>

        <GlassPanel strong className="fade-in p-7">
          <p className="label-caps text-xs text-accent md:hidden">ColdWatch · Storage &amp; weather alerts</p>
          <h2 className="label-caps mt-1 text-2xl md:mt-0">Sign in</h2>
          <form
            onSubmit={onSubmit}
            noValidate
            className="mt-6 flex flex-col gap-4"
            aria-describedby={serverError ? 'login-error' : undefined}
          >
            <Field
              label="Username"
              autoComplete="username"
              autoCapitalize="none"
              spellCheck={false}
              error={errors.username?.message}
              {...register('username')}
            />
            <Field
              label="Password"
              type={showPassword ? 'text' : 'password'}
              autoComplete="current-password"
              error={errors.password?.message}
              {...register('password')}
              trailing={
                <button
                  type="button"
                  onClick={() => setShowPassword((s) => !s)}
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                  aria-pressed={showPassword}
                  className="flex h-10 w-10 items-center justify-center rounded-[10px] text-muted hover:text-text"
                >
                  {showPassword ? (
                    <EyeOff size={18} aria-hidden="true" />
                  ) : (
                    <Eye size={18} aria-hidden="true" />
                  )}
                </button>
              }
            />

            {serverError && (
              <div
                id="login-error"
                role="alert"
                className="rounded-control border border-critical/50 bg-critical/10 p-3 text-sm"
              >
                <p>{serverError.message}</p>
                {serverError.reference && (
                  <p className="num mt-1 text-xs text-muted">Reference: {serverError.reference}</p>
                )}
              </div>
            )}

            <AccentButton
              type="submit"
              loading={isSubmitting}
              icon={<LogIn size={18} aria-hidden="true" />}
              className="mt-2 w-full"
            >
              {isSubmitting ? 'Signing in…' : 'Sign in'}
            </AccentButton>
          </form>

          {showDemoAccounts && (
            <DemoAccounts
              onPick={(username) => {
                setValue('username', username);
                setFocus('password');
              }}
            />
          )}
        </GlassPanel>
      </div>
    </div>
  );
}
