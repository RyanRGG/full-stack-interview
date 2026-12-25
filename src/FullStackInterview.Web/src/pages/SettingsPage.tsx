import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { GoalField, InterviewDateField, LevelField, TracksField } from '../components/preferences'
import { SignOutButton } from '../components/SignOutButton'
import { Field, fieldError, FormError, LoadError, Loading, onSubmit, SubmitButton } from '../components/ui'
import { post, put, type Preferences } from '../lib/api'
import { profileQuery, sessionQuery, useIdentityChanged } from '../lib/queries'

export function SettingsPage() {
  const { data: user } = useQuery(sessionQuery)
  const profile = useQuery(profileQuery)
  return (
    <>
      <title>Settings · FullStackInterview</title>
      <header className="page-head">
        <h1>Settings</h1>
        <p>Signed in as {user?.email}</p>
      </header>
      <section className="panel" aria-labelledby="preferences">
        <h2 id="preferences">Interview preferences</h2>
        {profile.data ? (
          <PreferencesForm saved={profile.data} />
        ) : profile.error ? (
          <LoadError error={profile.error} retry={profile.refetch} />
        ) : (
          <Loading label="Loading preferences" />
        )}
      </section>
      <section className="panel" aria-labelledby="security">
        <h2 id="security">Password and sessions</h2>
        <PasswordForm email={user?.email ?? ''} />
        <Sessions />
      </section>
      <section className="panel" aria-labelledby="data">
        <h2 id="data">Your data</h2>
        <p>We store your email address, a hash of your password, your bookmarks, and the preferences on this page.</p>
        <a className="button button-quiet" href="/api/account/export" download>
          Download your data
        </a>
        <DeleteAccount />
      </section>
    </>
  )
}

function PreferencesForm({ saved }: { saved: Preferences }) {
  const client = useQueryClient()
  // Only unsaved edits are held here, so a background refresh never discards them.
  const [edits, setEdits] = useState<Preferences | null>(null)
  const value = edits ?? saved
  const save = useMutation({
    mutationFn: (next: Preferences) => put<Preferences>('/api/profile', next),
    onSuccess: (result) => {
      client.setQueryData(profileQuery.queryKey, result)
      setEdits(null)
    },
  })
  const field = (name: string) => ({
    value,
    error: fieldError(save.error, name),
    onChange: (next: Preferences) => {
      save.reset()
      setEdits(next)
    },
  })

  return (
    <form onSubmit={onSubmit(save.isPending, () => save.mutate(value))} noValidate>
      <FormError error={save.error} />
      <TracksField {...field('skills')} />
      <LevelField {...field('targetLevel')} />
      <GoalField {...field('weeklyGoalMinutes')} />
      <InterviewDateField {...field('interviewDate')} />
      <SubmitButton pending={save.isPending} pendingLabel="Saving">
        Save preferences
      </SubmitButton>
      <p role="status">{save.isSuccess && 'Preferences saved.'}</p>
    </form>
  )
}

function PasswordForm({ email }: { email: string }) {
  const form = useRef<HTMLFormElement>(null)
  const change = useMutation({
    mutationFn: (body: { currentPassword: string; password: string }) => post('/api/account/password', body),
    onSuccess: () => form.current?.reset(),
  })
  return (
    <form
      ref={form}
      onSubmit={onSubmit(change.isPending, (data) =>
        change.mutate({
          currentPassword: String(data.get('currentPassword')),
          password: String(data.get('password')),
        }),
      )}
    >
      <FormError error={change.error} />
      {/* Tells password managers which account is changing. */}
      <input type="text" name="username" autoComplete="username" value={email} readOnly hidden />
      <Field
        label="Current password"
        name="currentPassword"
        type="password"
        autoComplete="current-password"
        required
        error={fieldError(change.error, 'currentPassword')}
      />
      <Field
        label="New password"
        name="password"
        type="password"
        autoComplete="new-password"
        required
        minLength={10}
        maxLength={128}
        hint="At least 10 characters."
        error={fieldError(change.error, 'password')}
      />
      <SubmitButton pending={change.isPending} pendingLabel="Changing password">
        Change password
      </SubmitButton>
      <p role="status">{change.isSuccess && 'Password changed. Other devices will be signed out within a minute.'}</p>
    </form>
  )
}

function Sessions() {
  const signOutOthers = useMutation({ mutationFn: () => post('/api/account/sign-out-others') })
  return (
    <div className="stack">
      <FormError error={signOutOthers.error} />
      <div className="actions">
        <SignOutButton />
        <button
          type="button"
          className="button button-quiet"
          aria-disabled={signOutOthers.isPending}
          onClick={() => !signOutOthers.isPending && signOutOthers.mutate()}
        >
          Sign out other devices
        </button>
      </div>
      <p role="status">{signOutOthers.isSuccess && 'Other devices will be signed out within a minute.'}</p>
    </div>
  )
}

function DeleteAccount() {
  const identityChanged = useIdentityChanged()
  const remove = useMutation({
    mutationFn: (password: string) => post('/api/account/delete', { password }),
    onSuccess: identityChanged,
  })
  return (
    <details>
      <summary className="danger">Delete your account</summary>
      <form onSubmit={onSubmit(remove.isPending, (form) => remove.mutate(String(form.get('password'))))}>
        <p>This permanently deletes your account and preferences. It can't be undone.</p>
        <Field
          label="Enter your password to confirm"
          name="password"
          type="password"
          autoComplete="current-password"
          required
          error={fieldError(remove.error, 'password')}
        />
        <FormError error={remove.error} />
        <SubmitButton className="button button-danger" pending={remove.isPending} pendingLabel="Deleting">
          Delete account
        </SubmitButton>
      </form>
    </details>
  )
}
