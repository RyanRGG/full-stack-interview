import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { LoadError, Loading, TrackGlyph } from '../components/ui'
import type { Topic } from '../lib/api'
import { profileQuery, skillsQuery } from '../lib/queries'
import { NotFoundPage } from './errors'

export function StudyPage() {
  const skills = useQuery(skillsQuery)
  const { data: profile } = useQuery(profileQuery)
  if (skills.error) return <LoadError error={skills.error} retry={skills.refetch} />
  if (!skills.data) return <Loading label="Loading tracks" />

  return (
    <>
      <title>Study · FullStackInterview</title>
      <header className="page-head">
        <h1>Study</h1>
        <p>See what each track covers. Study questions are still being written and reviewed.</p>
      </header>
      <ul className="tracks">
        {skills.data.map((skill) => (
          <li key={skill.slug}>
            <Link className="track" to={`/study/${skill.slug}`}>
              <TrackGlyph slug={skill.slug} />
              <span>
                <strong>{skill.name}</strong>
                <small>{skill.description}</small>
              </span>
              {profile?.skills.includes(skill.slug) && <span className="tag">Yours</span>}
            </Link>
          </li>
        ))}
      </ul>
    </>
  )
}

export function TrackPage() {
  const { slug } = useParams()
  const skills = useQuery(skillsQuery)
  if (skills.error) return <LoadError error={skills.error} retry={skills.refetch} />
  if (!skills.data) return <Loading label="Loading track" />
  const skill = skills.data.find((item) => item.slug === slug)
  if (!skill) return <NotFoundPage />

  const groups = Map.groupBy(skill.topics, groupName)
  return (
    <>
      <title>{`${skill.name} · FullStackInterview`}</title>
      <p>
        <Link to="/study">All tracks</Link>
      </p>
      <header className="page-head">
        <h1>{skill.name}</h1>
        <p>{skill.description}</p>
      </header>
      <div className="topic-groups">
        {[...groups].map(([name, topics]) => (
          <section key={name} className="panel">
            <h2>{name}</h2>
            <ul className="topics">
              {topics.map((topic) => (
                <li key={topic.slug}>{topic.name}</li>
              ))}
            </ul>
          </section>
        ))}
      </div>
    </>
  )
}

function groupName({ subtrack, tier }: Topic) {
  const name = tier === 'fundamental' ? 'Fundamentals' : 'Advanced'
  return subtrack ? `${subtrack} ${name.toLowerCase()}` : name
}
