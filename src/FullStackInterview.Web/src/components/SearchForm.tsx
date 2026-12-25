import { Field, onSubmit } from './ui'

/** Searches on submit. The key resets the box when the address changes, such as on "Clear" or Back. */
export function SearchForm({ label, value, onSearch }: { label: string; value: string; onSearch: (q: string) => void }) {
  return (
    <form
      role="search"
      className="search"
      key={value}
      onSubmit={onSubmit(false, (data) => onSearch(String(data.get('q')).trim()))}
    >
      <Field label={label} name="q" type="search" enterKeyHint="search" maxLength={100} defaultValue={value} />
      <button type="submit" className="button">
        Search
      </button>
    </form>
  )
}
