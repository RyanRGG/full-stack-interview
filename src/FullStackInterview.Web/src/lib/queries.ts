import { MutationCache, QueryCache, QueryClient, queryOptions, useQueryClient } from '@tanstack/react-query'
import { ApiError, get, getSession, type AdminSummary, type Preferences, type Skill } from './api'

export const sessionQuery = queryOptions({ queryKey: ['session'], queryFn: getSession, staleTime: 5 * 60_000 })
export const profileQuery = queryOptions({ queryKey: ['profile'], queryFn: () => get<Preferences>('/api/profile') })
export const skillsQuery = queryOptions({
  queryKey: ['skills'],
  queryFn: () => get<Skill[]>('/api/skills'),
  staleTime: Infinity,
})
export const adminQuery = queryOptions({
  queryKey: ['admin'],
  queryFn: () => get<AdminSummary>('/api/admin/summary'),
})

export function createQueryClient() {
  // If a session has ended, re-reading it sends the visitor to the sign-in page.
  const onError = (error: Error) => {
    if (error instanceof ApiError && error.status === 401 && !error.code) {
      void client.invalidateQueries({ queryKey: sessionQuery.queryKey })
    }
  }
  const client: QueryClient = new QueryClient({
    queryCache: new QueryCache({ onError }),
    mutationCache: new MutationCache({ onError }),
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        retry: (count, error) => count < 2 && !(error instanceof ApiError && error.status >= 400 && error.status < 500),
      },
    },
  })
  return client
}

/** Call after signing in or out: drops the previous person's data, then reads the new session. */
export function useIdentityChanged() {
  const client = useQueryClient()
  return async () => {
    client.removeQueries({ predicate: (query) => query.queryKey[0] !== 'session' })
    await client.refetchQueries({ queryKey: sessionQuery.queryKey })
  }
}
