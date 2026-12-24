import { useMutation, useQuery } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import { Brand } from '../components/AppShell'
import { Field, fieldError, FormError, Loading, onSubmit, SubmitButton } from '../components/ui'
import { ApiError, post } from '../lib/api'
import { useIdentityChanged } from '../lib/queries'

function AuthPage({ title, children }: { title: string; children: ReactNode }) {
  return (
    <main className="auth">
      <title>{`${title} · FullStackInterview`}</title>
      <Brand />
      <h1>{title}</h1>
      {children}
    </main>
  )
}

const text = (form: FormData, name: string) => String(form.get(name) ?? '')
const passwordHint = 'At least 10 characters. A few unrelated words work well.'

export function LoginPage() {
  const identityChanged = useIdentityChanged()
  const notice = (useLocation().state as { notice?: string } | null)?.notice
  const login = useMutation({
    mutationFn: (body: { email: string; password: string; remember: boolean }) => post('/api/auth/login', body),
    onSuccess: identityChanged, // SignedOutOnly then redirects.
  })
  const unconfirmed = login.error instanceof ApiError && login.error.code === 'email_not_confirmed'

  return (
    <AuthPage title="Sign in">
      {notice && (
        <p className="notice" role="status">
          {notice}
        </p>
      )}
      <form
        onSubmit={onSubmit(login.isPending, (form) =>
          login.mutate({
            email: text(form, 'email'),
            password: text(form, 'password'),
            remember: form.has('remember'),
          }),
        )}
      >
        <FormError error={login.error} />
        {unconfirmed && <ResendConfirmation email={login.variables?.email ?? ''} />}
        <Field label="Email" name="email" type="email" autoComplete="username" required />
        <Field label="Password" name="password" type="password" autoComplete="current-password" required />
        <label className="check">
          <input type="checkbox" name="remember" defaultChecked />
          <span>Keep me signed in on this device</span>
        </label>
        <SubmitButton pending={login.isPending} pendingLabel="Signing in">
          Sign in
        </SubmitButton>
      </form>
      <p>
        <Link to="/forgot-password">Forgot your password?</Link>
      </p>
      <p>
        New here? <Link to="/register">Create an account</Link>
      </p>
    </AuthPage>
  )
}

export function RegisterPage() {
  const navigate = useNavigate()
  const register = useMutation({
    mutationFn: (body: { email: string; password: string }) => post('/api/auth/register', body),
    onSuccess: (_, { email }) => navigate('/check-email', { state: { email } }),
  })

  return (
    <AuthPage title="Create your account">
      <p className="lede">Interview practice for C#/.NET, JavaScript, TypeScript and SQL.</p>
      <form
        onSubmit={onSubmit(register.isPending, (form) =>
          register.mutate({ email: text(form, 'email'), password: text(form, 'password') }),
        )}
      >
        <FormError error={register.error} />
        <Field
          label="Email"
          name="email"
          type="email"
          autoComplete="username"
          required
          error={fieldError(register.error, 'email')}
        />
        <Field
          label="Password"
          name="password"
          type="password"
          autoComplete="new-password"
          required
          minLength={10}
          maxLength={128}
          hint={passwordHint}
          error={fieldError(register.error, 'password')}
        />
        <SubmitButton pending={register.isPending} pendingLabel="Creating account">
          Create account
        </SubmitButton>
      </form>
      <p>
        Already have an account? <Link to="/login">Sign in</Link>
      </p>
    </AuthPage>
  )
}

export function CheckEmailPage() {
  const email = (useLocation().state as { email?: string } | null)?.email
  return (
    <AuthPage title="Check your email">
      <p>
        We sent a link to {email ? <strong>{email}</strong> : 'your email address'}. Open it to finish creating your
        account. It works for 2 hours.
      </p>
      {import.meta.env.DEV && (
        <p className="hint">
          Development: the message is a text file in <code>src/FullStackInterview.Api/App_Data/mail</code>.
        </p>
      )}
      {email && <ResendConfirmation email={email} />}
      <p>
        <Link to="/login">Back to sign in</Link>
      </p>
    </AuthPage>
  )
}

function ResendConfirmation({ email }: { email: string }) {
  const resend = useMutation({ mutationFn: () => post('/api/auth/resend-confirmation', { email }) })
  if (resend.isSuccess) return <p role="status">Sent. Check your inbox and your spam folder.</p>
  return (
    <>
      <FormError error={resend.error} />
      <button
        type="button"
        className="button button-quiet"
        aria-disabled={resend.isPending}
        onClick={() => !resend.isPending && resend.mutate()}
      >
        Send the link again
      </button>
    </>
  )
}

/** Emailed links carry their token in the fragment, so it never reaches server logs. */
function useEmailLink() {
  const params = new URLSearchParams(useLocation().hash.slice(1))
  return { userId: params.get('userId') ?? '', token: params.get('token') ?? '' }
}

export function ConfirmEmailPage() {
  const link = useEmailLink()
  // A query rather than an effect, because it runs once even if the page mounts twice.
  const confirm = useQuery({
    queryKey: ['confirm-email', link.userId, link.token],
    queryFn: async () => {
      await post('/api/auth/confirm-email', link)
      return true
    },
    staleTime: Infinity,
    retry: false,
  })

  if (confirm.data) {
    return (
      <AuthPage title="Email confirmed">
        <p>Your account is ready.</p>
        <Link className="button" to="/login">
          Continue
        </Link>
      </AuthPage>
    )
  }
  return (
    <AuthPage title={confirm.error ? 'This link did not work' : 'Confirming your email'}>
      {confirm.error ? (
        <>
          <FormError error={linkError(confirm.error)} />
          <p>Sign in with your email and password, and we'll offer to send a new link.</p>
          <Link className="button" to="/login">
            Go to sign in
          </Link>
        </>
      ) : (
        <Loading label="One moment" />
      )}
    </AuthPage>
  )
}

export function ForgotPasswordPage() {
  const forgot = useMutation({ mutationFn: (email: string) => post('/api/auth/forgot-password', { email }) })
  if (forgot.isSuccess) {
    return (
      <AuthPage title="Check your email">
        <p role="status">
          If <strong>{forgot.variables}</strong> has an account, a link to choose a new password is on its way. It works
          for 2 hours.
        </p>
        <p>
          <Link to="/login">Back to sign in</Link>
        </p>
      </AuthPage>
    )
  }
  return (
    <AuthPage title="Reset your password">
      <p>Enter your email and we'll send you a link to choose a new password.</p>
      <form onSubmit={onSubmit(forgot.isPending, (form) => forgot.mutate(text(form, 'email')))}>
        <FormError error={forgot.error} />
        <Field label="Email" name="email" type="email" autoComplete="username" required />
        <SubmitButton pending={forgot.isPending} pendingLabel="Sending">
          Send link
        </SubmitButton>
      </form>
      <p>
        <Link to="/login">Back to sign in</Link>
      </p>
    </AuthPage>
  )
}

export function ResetPasswordPage() {
  const link = useEmailLink()
  const navigate = useNavigate()
  const identityChanged = useIdentityChanged()
  const reset = useMutation({
    mutationFn: (password: string) => post('/api/auth/reset-password', { ...link, password }),
    onSuccess: async () => {
      await identityChanged()
      await navigate('/login', { state: { notice: 'Password changed. Sign in with your new password.' } })
    },
  })
  const error = reset.error && linkError(reset.error)

  return (
    <AuthPage title="Choose a new password">
      <form onSubmit={onSubmit(reset.isPending, (form) => reset.mutate(text(form, 'password')))}>
        <FormError error={error} />
        <Field
          label="New password"
          name="password"
          type="password"
          autoComplete="new-password"
          required
          minLength={10}
          maxLength={128}
          hint={passwordHint}
          error={fieldError(reset.error, 'password')}
        />
        <SubmitButton pending={reset.isPending} pendingLabel="Saving">
          Save new password
        </SubmitButton>
      </form>
      <p>
        <Link to="/forgot-password">Send me a new link</Link>
      </p>
    </AuthPage>
  )
}

/** A mangled link fails request parsing, which has no useful message of its own. */
function linkError(error: Error) {
  const mangled = error instanceof ApiError && error.status === 400 && !error.code && !error.fields.password
  return mangled ? new Error('This link is incomplete. Open it again from the email, or request a new one.') : error
}
