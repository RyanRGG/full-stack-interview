import { useQuery } from '@tanstack/react-query'
import { useEffect, useRef } from 'react'
import { NavLink, Outlet, ScrollRestoration, useLocation } from 'react-router'
import { sessionQuery } from '../lib/queries'
import { Icon, type IconName } from './icons'

interface Destination {
  to: string
  label: string
  icon: IconName
  later?: boolean
}

export const destinations: Record<IconName, Destination> = {
  dashboard: { to: '/', label: 'Dashboard', icon: 'dashboard' },
  study: { to: '/study', label: 'Study', icon: 'study' },
  practice: { to: '/practice', label: 'Practice', icon: 'practice', later: true },
  coding: { to: '/coding', label: 'Coding', icon: 'coding', later: true },
  mock: { to: '/mock-interviews', label: 'Mock interviews', icon: 'mock', later: true },
  progress: { to: '/progress', label: 'Progress', icon: 'progress', later: true },
  settings: { to: '/settings', label: 'Settings', icon: 'settings' },
  admin: { to: '/admin', label: 'Admin', icon: 'admin' },
  more: { to: '/more', label: 'More', icon: 'more' },
}

const d = destinations
const tabs = [d.dashboard, d.study, d.practice, d.progress, d.more]
const sidebar = [d.dashboard, d.study, d.practice, d.coding, d.mock, d.progress, d.settings]
const underMore = [d.coding, d.mock, d.settings, d.admin].map((item) => item.to)

export function AppShell() {
  const { data: user } = useQuery(sessionQuery)
  const { pathname } = useLocation()
  const main = useRef<HTMLElement>(null)
  const shown = useRef(pathname)

  // Move focus with the page, so that keyboard and screen reader users start at the new content.
  useEffect(() => {
    if (shown.current !== pathname) main.current?.focus({ preventScroll: true })
    shown.current = pathname
  }, [pathname])

  return (
    <div className="shell">
      <a className="skip-link" href="#main">
        Skip to content
      </a>
      <nav className="sidebar" aria-label="Main">
        <Brand />
        <ul>
          {(user?.isAdmin ? [...sidebar, d.admin] : sidebar).map((item) => (
            <li key={item.to}>
              <NavLink to={item.to} end={item.to === '/'}>
                <Icon name={item.icon} />
                <span>{item.label}</span>
                {item.later && <span className="tag">Later</span>}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
      <main id="main" ref={main} tabIndex={-1}>
        <Outlet />
      </main>
      <nav className="tabbar" aria-label="Main">
        <ul>
          {tabs.map((item) => (
            <li key={item.to}>
              <NavLink
                to={item.to}
                end={item.to === '/'}
                className={({ isActive }) =>
                  isActive || (item.icon === 'more' && underMore.some((path) => pathname.startsWith(path))) ? 'active' : ''
                }
              >
                <Icon name={item.icon} />
                <span>{item.label}</span>
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
      <ScrollRestoration />
    </div>
  )
}

export function Brand() {
  return (
    <p className="brand">
      <img src="/icon.svg" alt="" width="28" height="28" />
      FullStackInterview
    </p>
  )
}
