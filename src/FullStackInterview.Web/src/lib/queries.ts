import {
  keepPreviousData,
  MutationCache,
  QueryCache,
  QueryClient,
  queryOptions,
  useQueryClient,
} from '@tanstack/react-query'
import {
  ApiError,
  get,
  getSession,
  type AdminQuestion,
  type AdminQuestionRow,
  type AdminSummary,
  type Page,
  type Preferences,
  type QuestionRow,
  type Skill,
  type StudyQuestion,
} from './api'

export const sessionQuery = queryOptions({ queryKey: ['session'], queryFn: getSession, staleTime: 5 * 60_000 })
export const profileQuery = queryOptions({ queryKey: ['profile'], queryFn: () => get<Preferences>('/api/profile') })
export const skillsQuery = queryOptions({
  queryKey: ['skills'],
  queryFn: () => get<Skill[]>('/api/skills'),
  staleTime: 60_000,
})
export const adminQuery = queryOptions({
  queryKey: ['admin', 'summary'],
  queryFn: () => get<AdminSummary>('/api/admin/summary'),
})

/** Query keys start with "questions" or "admin", so a change can refresh everything that it affects. */
export const questionsQuery = (search: string) =>
  queryOptions({
    queryKey: ['questions', 'list', search],
    queryFn: () => get<Page<QuestionRow>>(`/api/questions?${search}`),
    placeholderData: keepPreviousData,
  })
export const questionQuery = (key: string) =>
  queryOptions({
    queryKey: ['questions', 'one', key],
    queryFn: () => get<StudyQuestion>(`/api/questions/${encodeURIComponent(key)}`),
  })
export const adminQuestionsQuery = (search: string) =>
  queryOptions({
    queryKey: ['admin', 'questions', search],
    queryFn: () => get<Page<AdminQuestionRow>>(`/api/admin/questions?${search}`),
    placeholderData: keepPreviousData,
  })
export const adminQuestionQuery = (key: string) =>
  queryOptions({
    queryKey: ['admin', 'question', key],
    queryFn: () => get<AdminQuestion>(`/api/admin/questions/${encodeURIComponent(key)}`),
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
