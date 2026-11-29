import React, { useEffect, useId, useState } from "react";
import clsx from "clsx";
import styles from "./styles.module.css";

/*
 * A small, read-only drawing of a state machine graph: nodes, transitions with their conditions, the
 * active state and the transition taken last, the way the package's live highlighting shows them in
 * the editor. Everything is laid out by hand in the viewBox's units.
 */

const center = (n) => ({ x: n.x + n.w / 2, y: n.y + n.h / 2 });

/** Where the ray from the node's center toward `p` leaves the node's rectangle. */
const clip = (n, p) => {
  const c = center(n);
  const dx = p.x - c.x;
  const dy = p.y - c.y;
  if (dx === 0 && dy === 0) return c;
  const t = Math.min(dx === 0 ? Infinity : n.w / 2 / Math.abs(dx), dy === 0 ? Infinity : n.h / 2 / Math.abs(dy));
  return { x: c.x + dx * t, y: c.y + dy * t };
};

/** A transition's path: straight, or a quadratic curve bent `bend` units to its left. */
const geometry = (from, to, bend = 0) => {
  const a = center(from);
  const b = center(to);
  const dx = b.x - a.x;
  const dy = b.y - a.y;
  const len = Math.hypot(dx, dy) || 1;
  const control = { x: (a.x + b.x) / 2 + (-dy / len) * bend, y: (a.y + b.y) / 2 + (dx / len) * bend };
  const start = clip(from, bend ? control : b);
  const end = clip(to, bend ? control : a);
  const d = bend
    ? `M ${start.x} ${start.y} Q ${control.x} ${control.y} ${end.x} ${end.y}`
    : `M ${start.x} ${start.y} L ${end.x} ${end.y}`;
  const mid = bend
    ? { x: 0.25 * start.x + 0.5 * control.x + 0.25 * end.x, y: 0.25 * start.y + 0.5 * control.y + 0.25 * end.y }
    : { x: (start.x + end.x) / 2, y: (start.y + end.y) / 2 };
  return { d, mid };
};

/** The dotted canvas a graph sits on. */
export const canvasClassName = styles.canvas;

/** Condition pills are monospace, so their width follows from their length. */
const pillWidth = (text) => text.length * 6.1 + 14;

/**
 * @param nodes  [{ id, label, x, y, w, h, kind?: 'entry' | 'any' }]
 * @param edges  [{ id, from, to, label?, bend?, labelDy? }]
 * @param active the active state's id
 * @param ticks  how long the active state has run, shown on it
 * @param last   the id of the transition taken last
 * @param labels 'all' shows every condition; 'last' only the one on the transition taken last
 * @param tokens [{ node, color, label }]: several machines running the same graph
 */
export default function StateGraph({ width, height, nodes, edges, active, ticks, last, labels = "all", tokens = [], title }) {
  const id = useId().replace(/:/g, "");
  const byId = Object.fromEntries(nodes.map((n) => [n.id, n]));

  return (
    <svg className={styles.graph} viewBox={`0 0 ${width} ${height}`} role="img" aria-label={title}>
      <defs>
        <marker id={`${id}-arrow`} viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
          <path d="M 0 0 L 10 5 L 0 10 z" className={styles.arrow} />
        </marker>
        <marker id={`${id}-arrow-taken`} viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
          <path d="M 0 0 L 10 5 L 0 10 z" className={styles.arrowTaken} />
        </marker>
      </defs>

      {edges.map((e) => {
        const { d } = geometry(byId[e.from], byId[e.to], e.bend);
        const taken = e.id === last;
        return (
          <path
            key={e.id}
            d={d}
            className={clsx(styles.edge, taken && styles.edgeTaken)}
            markerEnd={`url(#${id}-arrow${taken ? "-taken" : ""})`}
          />
        );
      })}

      {nodes.map((n) => {
        const isActive = n.id === active;
        return (
          <g key={n.id} className={clsx(styles.node, n.kind && styles[n.kind], isActive && styles.active)}>
            {isActive && <rect className={styles.glow} x={n.x - 4} y={n.y - 4} width={n.w + 8} height={n.h + 8} rx="9" />}
            <rect className={styles.box} x={n.x} y={n.y} width={n.w} height={n.h} rx="6" />
            {!n.kind && <rect className={styles.accent} x={n.x} y={n.y + 6} width="3" height={n.h - 12} rx="1.5" />}
            <text className={styles.label} x={n.x + n.w / 2} y={n.y + n.h / 2 + (isActive && ticks != null ? -3 : 4)} textAnchor="middle">
              {n.label}
            </text>
            {isActive && ticks != null && (
              <text className={styles.ticks} x={n.x + n.w / 2} y={n.y + n.h / 2 + 11} textAnchor="middle">
                {ticks} {ticks === 1 ? "tick" : "ticks"}
              </text>
            )}
          </g>
        );
      })}

      {edges.map((e) => {
        if (!e.label || (labels === "last" && e.id !== last)) return null;
        const { mid } = geometry(byId[e.from], byId[e.to], e.bend);
        const w = pillWidth(e.label);
        const y = mid.y + (e.labelDy ?? 0);
        return (
          <g key={e.id} className={clsx(styles.pill, e.id === last && styles.pillTaken)}>
            <rect x={mid.x - w / 2} y={y - 9} width={w} height="18" rx="9" />
            <text x={mid.x} y={y + 3.5} textAnchor="middle">{e.label}</text>
          </g>
        );
      })}

      {tokens.map((t, i) => {
        const n = byId[t.node];
        if (!n) return null;
        // Tokens sharing a node line up along its bottom edge, from the right.
        const sharing = tokens.slice(0, i).filter((o) => o.node === t.node).length;
        const cx = n.x + n.w - 10 - sharing * 17;
        const cy = n.y + n.h;
        return (
          <g key={t.label} className={styles.token} style={{ "--token": t.color }}>
            <circle cx={cx} cy={cy} r="8" />
            <text x={cx} y={cy + 3.5} textAnchor="middle">{t.label}</text>
          </g>
        );
      })}
    </svg>
  );
}

/**
 * Per step of a looping script: the active state, the step it was entered on, and the transition
 * taken last. The loop starts in the state the script's last transition leads to.
 */
export function buildTimeline(transitions, cycle) {
  const steps = [];
  let last = transitions[transitions.length - 1];
  let entered = last.at - cycle;
  for (let t = 0; t < cycle; t++) {
    const fired = transitions.find((transition) => transition.at === t);
    if (fired) {
      last = fired;
      entered = t;
    }
    steps.push({ state: last.to, entered, last });
  }
  return (tick) => {
    const i = ((tick % cycle) + cycle) % cycle;
    return { ...steps[i], ticksInState: i - steps[i].entered };
  };
}

/** A tick counter that advances every `stepMs`, unless the reader prefers reduced motion. */
export function useTicks(start, stepMs) {
  const [tick, setTick] = useState(start);
  useEffect(() => {
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return undefined;
    const timer = setInterval(() => setTick((t) => t + 1), stepMs);
    return () => clearInterval(timer);
  }, [stepMs]);
  return tick;
}
