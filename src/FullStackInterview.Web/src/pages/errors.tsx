import { Link, useRouteError } from 'react-router'

export function NotFoundPage() {
  return (
    <div className="solo">
      <title>Page not found · FullStackInterview</title>
      <h1>Page not found</h1>
      <p>The address may be mistyped, or the page may have moved.</p>
      <Link className="button" to="/">
        Go to the dashboard
      </Link>
    </div>
  )
}

export function CrashPage() {
  console.error(useRouteError())
  return (
    <main className="solo">
      <title>Something broke · FullStackInterview</title>
      <h1>This page stopped working</h1>
      <p>Your saved preferences are not affected. Reloading usually fixes it.</p>
      <button type="button" className="button" onClick={() => window.location.reload()}>
        Reload
      </button>
    </main>
  )
}
