import { useQuery } from '@tanstack/react-query'
import { LoadError, Loading } from '../components/ui'
import { adminQuery } from '../lib/queries'

export function AdminPage() {
  const summary = useQuery(adminQuery)
  if (summary.error) return <LoadError error={summary.error} retry={summary.refetch} />
  if (!summary.data) return <Loading label="Loading summary" />
  const { data } = summary
  const rows = [
    ['Accounts', data.accounts],
    ['Accounts with a confirmed email', data.confirmedAccounts],
    ['Accounts that finished setup', data.onboardedAccounts],
    ['Tracks', data.tracks],
    ['Topics', data.topics],
  ] as const
  return (
    <>
      <title>Admin · FullStackInterview</title>
      <header className="page-head">
        <h1>Admin</h1>
        <p>Question authoring and review will be added here.</p>
      </header>
      <dl className="panel facts">
        {rows.map(([label, value]) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd>{value.toLocaleString()}</dd>
          </div>
        ))}
      </dl>
    </>
  )
}
