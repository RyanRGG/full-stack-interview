export type Level = 'junior' | 'mid' | 'senior' | 'staff'

export interface SessionUser {
  email: string
  isAdmin: boolean
  onboarded: boolean
}

export interface Preferences {
  targetLevel: Level | null
  skills: string[]
  interviewDate: string | null
  weeklyGoalMinutes: number | null
}

export interface Topic {
  slug: string
  name: string
  subtrack: string | null
  tier: 'fundamental' | 'advanced'
}

export interface Skill {
  slug: string
  name: string
  description: string
  topics: Topic[]
}

export interface AdminSummary {
  accounts: number
  confirmedAccounts: number
  onboardedAccounts: number
  tracks: number
  topics: number
}

export type FieldErrors = Record<string, string | undefined>

export class ApiError extends Error {
  readonly status: number
  readonly code?: string
  readonly fields: FieldErrors

  constructor(status: number, message: string, code?: string, fields: FieldErrors = {}) {
    super(message)
    this.status = status
    this.code = code
    this.fields = fields
  }
}

interface Problem {
  title?: string
  code?: string
  errors?: Record<string, string[]>
}

let csrfToken: string | undefined

export async function getSession(): Promise<SessionUser | null> {
  const session = await send<{ user: SessionUser | null; csrfToken: string }>('GET', '/api/auth/session')
  csrfToken = session.csrfToken
  return session.user
}

export const get = <T>(path: string) => send<T>('GET', path)
export const post = (path: string, body: object = {}) => change<undefined>('POST', path, body)
export const put = <T>(path: string, body: object) => change<T>('PUT', path, body)

async function change<T>(method: string, path: string, body: object): Promise<T> {
  if (!csrfToken) await getSession()
  try {
    return await send<T>(method, path, body)
  } catch (error) {
    // The token belongs to one identity. Signing in from another tab makes this tab's token stale.
    if (!(error instanceof ApiError && error.code === 'csrf')) throw error
    await getSession()
    return send<T>(method, path, body)
  }
}

async function send<T>(method: string, path: string, body?: object): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, {
      method,
      headers: body && { 'Content-Type': 'application/json', 'X-CSRF-Token': csrfToken ?? '' },
      body: body && JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, "Can't reach the server. Check your connection and try again.")
  }

  const isJson = response.headers.get('Content-Type')?.includes('json') ?? false
  if (response.ok) return (isJson ? await response.json() : undefined) as T

  const problem: Problem = isJson ? await response.json().catch(() => ({})) : {}
  const fields = Object.fromEntries(Object.entries(problem.errors ?? {}).map(([key, list]) => [key, list[0]]))
  throw new ApiError(response.status, messageFor(response.status, problem), problem.code, fields)
}

function messageFor(status: number, problem: Problem) {
  if (problem.errors) return 'Check the highlighted answers.'
  if (status === 429) return 'Too many attempts. Wait a minute and try again.'
  if (status >= 500) return 'Something went wrong on our side. Try again in a moment.'
  if (status === 401 && !problem.code) return 'Your session has ended. Sign in again.'
  return problem.title ?? 'That request could not be completed.'
}
