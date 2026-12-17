import { Children, useEffect, useRef, useState, type ReactNode } from 'react';
import { AccessibilityInfo, Animated, Easing, Pressable, type PressableProps, type StyleProp, type ViewStyle } from 'react-native';
import Svg, { Circle, Path } from 'react-native-svg';
import { c } from './theme';

/*
 * Motion for a 2 GB Android 8 phone: only opacity and transforms, all on the native driver, nothing that lays out again per frame.
 * Everything here switches itself off when the person has asked the system to reduce motion.
 */

export function useReducedMotion(): boolean {
  const [reduced, setReduced] = useState(false);
  useEffect(() => {
    let live = true;
    AccessibilityInfo.isReduceMotionEnabled().then((v) => { if (live) setReduced(v); }).catch(() => undefined);
    const sub = AccessibilityInfo.addEventListener('reduceMotionChanged', setReduced);
    return () => { live = false; sub.remove(); };
  }, []);
  return reduced;
}

const OUT = Easing.bezier(0.2, 0.9, 0.25, 1);

/** A card arrives like a sheet of paper laid on the table: it rises, tilts flat (perspective rotateX) and fades in, each one a beat after the last. */
export function Reveal({ children, index = 0, style }: { children: ReactNode; index?: number; style?: StyleProp<ViewStyle> }) {
  const reduced = useReducedMotion();
  const t = useRef(new Animated.Value(0)).current;
  useEffect(() => {
    if (reduced) { t.setValue(1); return; }
    const anim = Animated.timing(t, { toValue: 1, duration: 520, delay: 90 + index * 70, easing: OUT, useNativeDriver: true });
    anim.start();
    return () => anim.stop();
  }, [t, index, reduced]);
  return (
    <Animated.View style={[style, {
      opacity: t,
      transform: [
        { perspective: 900 },
        { translateY: t.interpolate({ inputRange: [0, 1], outputRange: [26, 0] }) },
        { rotateX: t.interpolate({ inputRange: [0, 1], outputRange: ['14deg', '0deg'] }) },
        { scale: t.interpolate({ inputRange: [0, 1], outputRange: [0.97, 1] }) },
      ],
    }]}>
      {children}
    </Animated.View>
  );
}

/** Wraps each direct child in its own Reveal, in order, so a screen's cards stagger without every screen repeating the wiring. */
export function Stagger({ children }: { children: ReactNode }) {
  return <>{Children.toArray(children).map((child, i) => <Reveal key={i} index={i}>{child}</Reveal>)}</>;
}

/** A Pressable that gives under the finger (scale 0.97) and springs back, the physical feedback a cheap phone cannot vibrate for. */
export function Press({ children, style, disabled, ...props }: PressableProps & { children: ReactNode; style?: StyleProp<ViewStyle> }) {
  const reduced = useReducedMotion();
  const scale = useRef(new Animated.Value(1)).current;
  const to = (v: number) => { if (!reduced) Animated.spring(scale, { toValue: v, useNativeDriver: true, speed: 40, bounciness: 6 }).start(); };
  return (
    <Pressable {...props} disabled={disabled} onPressIn={(e) => { to(0.97); props.onPressIn?.(e); }} onPressOut={(e) => { to(1); props.onPressOut?.(e); }}>
      <Animated.View style={[style, { transform: [{ scale }] }]}>{children}</Animated.View>
    </Pressable>
  );
}

/**
 * The hero's backdrop: a low sun of concentric arcs in clay and ochre, drifting slowly, the way the design brief describes the
 * "warm, early morning" feel. Two shapes, one loop, no shadows or blurs, so it costs almost nothing to draw.
 */
export function HeroArt({ height = 220 }: { height?: number }) {
  const reduced = useReducedMotion();
  const t = useRef(new Animated.Value(0)).current;
  useEffect(() => {
    if (reduced) return;
    const loop = Animated.loop(Animated.sequence([
      Animated.timing(t, { toValue: 1, duration: 9000, easing: Easing.inOut(Easing.sin), useNativeDriver: true }),
      Animated.timing(t, { toValue: 0, duration: 9000, easing: Easing.inOut(Easing.sin), useNativeDriver: true }),
    ]));
    loop.start();
    return () => loop.stop();
  }, [t, reduced]);
  const drift = t.interpolate({ inputRange: [0, 1], outputRange: [0, -14] });
  const turn = t.interpolate({ inputRange: [0, 1], outputRange: ['0deg', '6deg'] });
  return (
    <Animated.View pointerEvents="none" style={{ position: 'absolute', right: -70, top: -40, width: 300, height, transform: [{ translateY: drift }, { rotate: turn }] }}>
      <Svg width={300} height={300} viewBox="0 0 300 300">
        <Circle cx={190} cy={120} r={120} fill={c.clay} opacity={0.16} />
        <Circle cx={190} cy={120} r={84} fill={c.ochre} opacity={0.14} />
        <Circle cx={190} cy={120} r={48} fill={c.ochre} opacity={0.22} />
        <Path d="M20 230 Q110 170 200 230 T380 230" stroke={c.onInk} strokeOpacity={0.12} strokeWidth={2} fill="none" />
        <Path d="M0 262 Q100 206 200 262 T400 262" stroke={c.onInk} strokeOpacity={0.08} strokeWidth={2} fill="none" />
      </Svg>
    </Animated.View>
  );
}

/** A number that counts up to its value the first time it is shown. */
export function CountUp({ to, render }: { to: number; render: (n: number) => ReactNode }) {
  const reduced = useReducedMotion();
  const [n, setN] = useState(reduced ? to : 0);
  useEffect(() => {
    if (reduced) { setN(to); return; }
    const start = Date.now(); const ms = 700; let raf = 0;
    const tick = () => { const p = Math.min(1, (Date.now() - start) / ms); setN(Math.round(to * (1 - Math.pow(1 - p, 3)))); if (p < 1) raf = requestAnimationFrame(tick); };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
  }, [to, reduced]);
  return <>{render(n)}</>;
}
