import type { Dialect, Format, Level, Status } from './api'

export const levels: { value: Level; name: string; detail: string }[] = [
  { value: 'junior', name: 'Junior', detail: 'Core concepts and simple, correct solutions' },
  { value: 'mid', name: 'Mid-level', detail: 'Applying concepts, debugging and edge cases' },
  { value: 'senior', name: 'Senior', detail: 'Tradeoffs, production issues and robust design' },
  { value: 'staff', name: 'Staff or principal', detail: 'Architecture, scale, migration and technical direction' },
]

/** Reads YYYY-MM-DD as a calendar date in the visitor's own time zone. */
export function parseDate(value: string) {
  const [year = 0, month = 1, day = 1] = value.split('-').map(Number)
  return new Date(year, month - 1, day)
}

export function toDateValue(date: Date) {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

export const formatDate = (value: string) =>
  parseDate(value).toLocaleDateString(undefined, { day: 'numeric', month: 'long', year: 'numeric' })

/** Whole calendar days from today; negative once the date has passed. */
export function daysUntil(value: string, now = new Date()) {
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate())
  // Rounding absorbs the 23- and 25-hour days around daylight saving changes.
  return Math.round((parseDate(value).getTime() - today.getTime()) / 86_400_000)
}

export function formatMinutes(minutes: number) {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  const parts = [hours && `${hours} ${hours === 1 ? 'hour' : 'hours'}`, rest && `${rest} minutes`]
  return parts.filter(Boolean).join(' ')
}

export const levelName = (level: Level) => levels.find((item) => item.value === level)?.name ?? level

export const formats: Record<Format, string> = {
  singleChoice: 'Single choice',
  multipleChoice: 'Multiple choice',
  codeReading: 'Code reading',
  debugging: 'Debugging',
  written: 'Written answer',
}

export const dialects: Record<Dialect, string> = {
  standard: 'Standard SQL',
  postgresql: 'PostgreSQL',
  tsql: 'SQL Server (T-SQL)',
}

export const statuses: Record<Status, string> = {
  draft: 'Draft',
  inReview: 'In review',
  published: 'Published',
  archived: 'Archived',
}

export const difficultyName = (difficulty: number) => `Difficulty ${difficulty} of 5`

export const count = (n: number, one: string, many = `${one}s`) => `${n.toLocaleString()} ${n === 1 ? one : many}`
