import { vi } from 'vitest'

export type Handler = (body: unknown, headers: Headers) => { status?: number; body?: unknown }

/** Replaces fetch with handlers keyed by "METHOD /path", and records each request. */
export function serve(handlers: Record<string, Handler>) {
  const calls: { key: string; body: unknown }[] = []
  vi.stubGlobal('fetch', async (path: string, init: RequestInit = {}) => {
    const key = `${init.method ?? 'GET'} ${path}`
    const body: unknown = init.body ? JSON.parse(String(init.body)) : undefined
    calls.push({ key, body })
    const handler = handlers[key]
    if (!handler) throw new Error(`Unexpected request: ${key}`)
    const result = handler(body, new Headers(init.headers))
    return result.body === undefined
      ? new Response(null, { status: result.status ?? 204 })
      : Response.json(result.body, { status: result.status ?? 200 })
  })
  return calls
}
