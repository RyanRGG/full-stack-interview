import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { LoadError, Loading, TrackGlyph } from '../components/ui'
import type { Preferences } from '../lib/api'
import { daysUntil, formatDate, formatMinutes, levels } from '../lib/format'
import { profileQuery, skillsQuery } from '../lib/queries'

export function DashboardPage() {
  const profile = useQuery(profileQuery)
  const skills = useQuery(skillsQuery)
  const failed = profile.error ? profile : skills.error ? skills : null
  if (failed?.error) return <LoadError error={failed.error} retry={failed.refetch} />
  if (!profile.data || !skills.data) return <Loading label="Loading your dashboard" />

  const level = levels.find((item) => item.value === profile.data.targetLevel)
  const chosen = skills.data.filter((skill) => profile.data.skills.includes(skill.slug))

  return (
    <>
      <title>Dashboard · FullStackInterview</title>
      <header className="page-head">
        <h1>{headline(profile.data)}</h1>
        <p>
          Preparing for {level?.name.toLowerCase()} roles
          {profile.data.interviewDate && `, interview on ${formatDate(profile.data.interviewDate)}`}.{' '}
          <Link to="/settings">Change</Link>
        </p>
      </header>

      <section aria-labelledby="tracks">
        <h2 id="tracks">Your tracks</h2>
        <ul className="tracks">
          {chosen.map((skill) => (
            <li key={skill.slug}>
              <Link className="track" to={`/study/${skill.slug}`}>
                <TrackGlyph slug={skill.slug} />
                <span>
                  <strong>{skill.name}</strong>
                  <small>{skill.topics.length} topics</small>
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="week" className="panel">
        <h2 id="week">This week</h2>
        <p>
          Your goal is {formatMinutes(profile.data.weeklyGoalMinutes ?? 0)}. No practice is recorded yet. Practice
          sessions haven't opened, and your time will count here once they do.
        </p>
        <Link className="button" to="/study">
          Browse topics
        </Link>
      </section>
    </>
  )
}

function headline({ interviewDate }: Preferences) {
  if (!interviewDate) return 'Your interview prep'
  const days = daysUntil(interviewDate)
  if (days < 0) return 'Your interview date has passed'
  if (days === 0) return 'Your interview is today'
  return days === 1 ? '1 day until your interview' : `${days} days until your interview`
}
