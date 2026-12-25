import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { createQueryClient } from './lib/queries'
import { routes } from './routes'
import { serve, type Handler } from './test-server'

export const skills = [
  { slug: 'sql', name: 'SQL', description: 'Queries', topics: [{ slug: 'j', name: 'Joins', subtrack: null, tier: 'fundamental', questions: 1 }] },
  { slug: 'javascript', name: 'JavaScript', description: 'Language', topics: [] },
]
export const saved = { targetLevel: 'senior', skills: ['sql'], interviewDate: null, weeklyGoalMinutes: 120 }

/** Renders the whole app at an address, with a stubbed server. */
export function open(path: string, user: object | null, handlers: Record<string, Handler> = {}) {
  const calls = serve({
    'GET /api/auth/session': () => ({ body: { user, csrfToken: 't' } }),
    'GET /api/skills': () => ({ body: skills }),
    'GET /api/profile': () => ({ body: saved }),
    ...handlers,
  })
  render(
    <QueryClientProvider client={createQueryClient()}>
      <RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />
    </QueryClientProvider>,
  )
  return calls
}
