import { useQuery } from '@tanstack/react-query'
import { Navigate, Outlet, useLocation } from 'react-router'
import { sessionQuery } from '../lib/queries'
import { NotFoundPage } from '../pages/errors'
import { LoadError, Loading } from './ui'

// These only choose which page to show. The API makes its own access checks.

export function SignedInOnly() {
  const session = useQuery(sessionQuery)
  const location = useLocation()
  if (session.data === undefined) return <SessionPending session={session} />
  if (!session.data) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  return <Outlet />
}

export function SignedOutOnly() {
  const session = useQuery(sessionQuery)
  const from = (useLocation().state as { from?: string } | null)?.from
  if (session.data === undefined) return <SessionPending session={session} />
  return session.data ? <Navigate to={from ?? '/'} replace /> : <Outlet />
}

export function OnboardedOnly() {
  const { data: user } = useQuery(sessionQuery)
  return user && !user.onboarded ? <Navigate to="/welcome" replace /> : <Outlet />
}

export function AdminOnly() {
  const { data: user } = useQuery(sessionQuery)
  return user?.isAdmin ? <Outlet /> : <NotFoundPage />
}

function SessionPending({ session }: { session: { error: Error | null; refetch: () => unknown } }) {
  return (
    <main className="solo">
      {session.error ? <LoadError error={session.error} retry={session.refetch} /> : <Loading />}
    </main>
  )
}
