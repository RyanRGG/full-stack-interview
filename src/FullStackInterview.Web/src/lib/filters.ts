import { useSearchParams } from 'react-router'

/** Keeps a list's filters in the address, so that the back button and shared links restore them. */
export function useFilters(names: readonly string[]) {
  const [params, setParams] = useSearchParams()
  const update = (changes: Record<string, string>) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        // Any change of filter starts again from the first page.
        next.delete('page')
        for (const [name, value] of Object.entries(changes)) {
          if (value) next.set(name, value)
          else next.delete(name)
        }
        return next
      },
      { replace: true, preventScrollReset: !('page' in changes) },
    )

  // Only known names reach the API.
  const known = new URLSearchParams([...params].filter(([name, value]) => value && [...names, 'page'].includes(name)))
  return {
    value: (name: string) => params.get(name) ?? '',
    update,
    search: known.toString(),
    active: names.filter((name) => params.get(name)).length,
    clear: () => setParams({}, { replace: true }),
  }
}
