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
  questions: number
}

export interface Skill {
  slug: string
  name: string
  description: string
  topics: Topic[]
}

export type Format = 'singleChoice' | 'multipleChoice' | 'codeReading' | 'debugging' | 'written'
export type Dialect = 'standard' | 'postgresql' | 'tsql'
export type Status = 'draft' | 'inReview' | 'published' | 'archived'
export type Origin = 'human' | 'aiDraft'

export interface Page<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

interface QuestionFacts {
  key: string
  title: string
  track: string
  subtrack: string | null
  level: Level
  difficulty: number
  format: Format
  dialect: Dialect | null
  bookmarked: boolean
}

export interface QuestionRow extends QuestionFacts {
  topic: string
}

/** A question before its answer is revealed. The server sends no key with it. */
export interface StudyQuestion extends QuestionFacts {
  version: number
  topic: { slug: string; name: string }
  runtime: string | null
  prompt: string
  hint: string | null
  options: string[]
  tags: string[]
  prerequisites: { slug: string; name: string }[]
}

export interface Reference {
  title: string
  url: string
}

export interface RevealedAnswer {
  options: { correct: boolean; rationale: string | null }[]
  rubric: string[]
  answer: string | null
  explanation: string
  references: Reference[]
}

/** Question content as administrators edit it. The names match the import format. */
export interface QuestionContent {
  topic: string | null
  level: Level | null
  difficulty: number | null
  format: Format | null
  dialect: Dialect | null
  runtime: string | null
  origin: Origin | null
  title: string | null
  prompt: string | null
  hint: string | null
  options: { text: string | null; correct: boolean; rationale: string | null }[]
  rubric: (string | null)[]
  answer: string | null
  explanation: string | null
  tags: string[]
  prerequisites: string[]
  references: Reference[]
}

export interface AdminQuestionRow {
  key: string
  title: string
  track: string
  topic: string
  origin: Origin
  publishedVersion: number | null
  openVersion: number | null
  openStatus: Status | null
}

export interface AdminVersion {
  number: number
  status: Status
  revision: number
  content: QuestionContent
  events: { action: string; by: string | null; at: string }[]
}

export interface AdminQuestion {
  key: string
  versions: AdminVersion[]
}

export interface ImportReport {
  dryRun: boolean
  created: string[]
  newVersions: string[]
  unchanged: string[]
  errors: { location: string; id: string | null; field: string; message: string }[]
}

export interface AdminSummary {
  accounts: number
  confirmedAccounts: number
  onboardedAccounts: number
  drafts: number
  inReview: number
  published: { name: string; published: number }[]
}

export type FieldErrors = Record<string, string | undefined>

export class ApiError extends Error {
  readonly status: number
  readonly code?: string
  readonly fields: FieldErrors
  /** The whole response, for the few callers that need more than a message. */
  readonly body: unknown

  constructor(status: number, message: string, code?: string, fields: FieldErrors = {}, body?: unknown) {
    super(message)
    this.status = status
    this.code = code
    this.fields = fields
    this.body = body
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
export const post = <T = undefined>(path: string, body: object = {}) => change<T>('POST', path, body)
export const put = <T>(path: string, body: object) => change<T>('PUT', path, body)
export const remove = (path: string) => change<undefined>('DELETE', path, {})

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
  throw new ApiError(response.status, messageFor(response.status, problem), problem.code, fields, problem)
}

function messageFor(status: number, problem: Problem) {
  if (problem.errors) return 'Check the highlighted answers.'
  if (status === 429) return 'Too many attempts. Wait a minute and try again.'
  if (status >= 500) return 'Something went wrong on our side. Try again in a moment.'
  if (status === 401 && !problem.code) return 'Your session has ended. Sign in again.'
  return problem.title ?? 'That request could not be completed.'
}
