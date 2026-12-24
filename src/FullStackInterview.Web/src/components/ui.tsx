import { useId, type ComponentProps, type FormEvent, type ReactNode } from 'react'
import { ApiError } from '../lib/api'

export function Loading({ label = 'Loading' }: { label?: string }) {
  return (
    <p className="loading" role="status">
      {label}…
    </p>
  )
}

export function LoadError({ error, retry }: { error: Error; retry: () => unknown }) {
  return (
    <div className="notice notice-error" role="alert">
      <p>{error.message}</p>
      <button type="button" className="button button-quiet" onClick={() => void retry()}>
        Try again
      </button>
    </div>
  )
}

/** Field errors appear beside their fields, so this shows only what applies to the whole form. */
export function FormError({ error }: { error: Error | null }) {
  if (!error) return null
  return (
    <p className="notice notice-error" role="alert">
      {error.message}
    </p>
  )
}

export const fieldError = (error: Error | null, name: string) =>
  error instanceof ApiError ? error.fields[name] : undefined

type FieldProps = ComponentProps<'input'> & { label: string; hint?: ReactNode; error?: string }

export function Field({ label, hint, error, ...input }: FieldProps) {
  const id = useId()
  const described = [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ')
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {hint && (
        <p className="hint" id={`${id}-hint`}>
          {hint}
        </p>
      )}
      <input id={id} aria-invalid={error ? true : undefined} aria-describedby={described || undefined} {...input} />
      {error && (
        <p className="field-error" id={`${id}-error`}>
          {error}
        </p>
      )}
    </div>
  )
}

type SubmitProps = ComponentProps<'button'> & { pending: boolean; pendingLabel: string }

export function SubmitButton({ pending, pendingLabel, children, className = 'button', ...rest }: SubmitProps) {
  return (
    <button type="submit" className={className} aria-disabled={pending} {...rest}>
      {pending ? `${pendingLabel}…` : children}
    </button>
  )
}

/** Runs a form handler without a page load, and ignores repeat submits while one is running. */
export const onSubmit = (pending: boolean, run: (form: FormData) => void) => (event: FormEvent<HTMLFormElement>) => {
  event.preventDefault()
  if (!pending) run(new FormData(event.currentTarget))
}

const glyphs: Record<string, string> = { 'csharp-dotnet': 'C#', javascript: 'JS', typescript: 'TS', sql: 'SQL' }

export function TrackGlyph({ slug }: { slug: string }) {
  return (
    <span className="glyph" aria-hidden="true">
      {glyphs[slug] ?? '{}'}
    </span>
  )
}
