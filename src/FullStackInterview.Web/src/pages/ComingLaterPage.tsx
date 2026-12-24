import { Link } from 'react-router'

const features = {
  practice: {
    title: 'Practice',
    detail: 'You will be able to take timed or untimed question sets by track and topic, then review every answer.',
  },
  coding: {
    title: 'Coding',
    detail: 'You will be able to write C#, JavaScript, TypeScript and SQL here and run it against tests.',
  },
  mock: {
    title: 'Mock interviews',
    detail: 'You will be able to answer one question at a time and get feedback on your reasoning.',
  },
  progress: {
    title: 'Progress',
    detail: 'Once you can practice, this page will show what you have covered and which topics need another look.',
  },
}

export function ComingLaterPage({ feature }: { feature: keyof typeof features }) {
  const { title, detail } = features[feature]
  return (
    <>
      <title>{`${title} · FullStackInterview`}</title>
      <header className="page-head">
        <h1>{title}</h1>
      </header>
      <section className="panel">
        <h2>Not available yet</h2>
        <p>{detail}</p>
        <Link className="button" to="/study">
          Browse topics
        </Link>
      </section>
    </>
  )
}
