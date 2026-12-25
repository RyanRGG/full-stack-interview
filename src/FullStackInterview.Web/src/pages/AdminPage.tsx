import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { LoadError, Loading } from '../components/ui'
import { adminQuery } from '../lib/queries'

export function AdminPage() {
  const summary = useQuery(adminQuery)
  if (summary.error) return <LoadError error={summary.error} retry={summary.refetch} />
  if (!summary.data) return <Loading label="Loading summary" />
  const { data } = summary
  return (
    <>
      <title>Admin · FullStackInterview</title>
      <header className="page-head">
        <h1>Admin</h1>
      </header>
      <section className="panel" aria-labelledby="question-bank">
        <h2 id="question-bank">Question bank</h2>
        <p>Learners see published questions only.</p>
        <Facts
          rows={[
            ['Waiting for review', data.inReview],
            ['Drafts', data.drafts],
            ...data.published.map((track): [string, number] => [`Published in ${track.name}`, track.published]),
          ]}
        />
        <div className="actions">
          <Link className="button" to={data.inReview > 0 ? '/admin/questions?status=inReview' : '/admin/questions'}>
            {data.inReview > 0 ? 'Review questions' : 'Open question bank'}
          </Link>
          <Link className="button button-quiet" to="/admin/import">
            Import questions
          </Link>
        </div>
      </section>
      <section className="panel" aria-labelledby="accounts">
        <h2 id="accounts">Accounts</h2>
        <Facts
          rows={[
            ['All accounts', data.accounts],
            ['With a confirmed email', data.confirmedAccounts],
            ['Finished setup', data.onboardedAccounts],
          ]}
        />
      </section>
    </>
  )
}

function Facts({ rows }: { rows: [string, number][] }) {
  return (
    <dl className="facts">
      {rows.map(([label, value]) => (
        <div key={label}>
          <dt>{label}</dt>
          <dd>{value.toLocaleString()}</dd>
        </div>
      ))}
    </dl>
  )
}
