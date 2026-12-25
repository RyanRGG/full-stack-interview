import { useId, type ComponentProps, type FormEvent, type ReactNode } from 'react'
import { ApiError, type Page } from '../lib/api'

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

type SelectProps = ComponentProps<'select'> & { label: string; error?: string; options: [value: string, name: string][] }

export function Select({ label, error, options, ...select }: SelectProps) {
  const id = useId()
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <select id={id} aria-invalid={error ? true : undefined} aria-describedby={error && `${id}-error`} {...select}>
        {options.map(([value, name]) => (
          <option key={value} value={value}>
            {name}
          </option>
        ))}
      </select>
      {error && (
        <p className="field-error" id={`${id}-error`}>
          {error}
        </p>
      )}
    </div>
  )
}

type TextAreaProps = ComponentProps<'textarea'> & { label: string; hint?: ReactNode; error?: string }

export function TextArea({ label, hint, error, ...area }: TextAreaProps) {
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
      <textarea id={id} aria-invalid={error ? true : undefined} aria-describedby={described || undefined} {...area} />
      {error && (
        <p className="field-error" id={`${id}-error`}>
          {error}
        </p>
      )}
    </div>
  )
}

export function Pager({ page, onPage }: { page: Page<unknown>; onPage: (page: number) => void }) {
  const last = Math.max(1, Math.ceil(page.total / page.pageSize))
  if (last === 1 && page.page === 1) return null
  return (
    <nav className="pager" aria-label="Pages">
      <button type="button" className="button button-quiet" disabled={page.page <= 1} onClick={() => onPage(page.page - 1)}>
        Previous
      </button>
      <span>
        Page {page.page} of {last}
      </span>
      <button type="button" className="button button-quiet" disabled={page.page >= last} onClick={() => onPage(page.page + 1)}>
        Next
      </button>
    </nav>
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
