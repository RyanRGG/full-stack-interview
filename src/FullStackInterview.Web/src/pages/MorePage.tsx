import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { destinations as d } from '../components/AppShell'
import { Icon } from '../components/icons'
import { SignOutButton } from '../components/SignOutButton'
import { sessionQuery } from '../lib/queries'

export function MorePage() {
  const { data: user } = useQuery(sessionQuery)
  const items = [d.settings, d.coding, d.mock, ...(user?.isAdmin ? [d.admin] : [])]
  return (
    <>
      <title>More · FullStackInterview</title>
      <header className="page-head">
        <h1>More</h1>
        <p>Signed in as {user?.email}</p>
      </header>
      <ul className="menu">
        {items.map((item) => (
          <li key={item.to}>
            <Link to={item.to}>
              <Icon name={item.icon} />
              <span>{item.label}</span>
              {item.later && <span className="tag">Later</span>}
            </Link>
          </li>
        ))}
      </ul>
      <SignOutButton />
    </>
  )
}
