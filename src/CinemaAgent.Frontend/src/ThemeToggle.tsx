import styles from './Cinema.module.css';

export type Theme = 'light' | 'dark';

export function ThemeToggle({ theme, onToggle }: { theme: Theme; onToggle: () => void }) {
  const action = theme === 'dark' ? 'Włącz jasny motyw' : 'Włącz ciemny motyw';
  return (
    <button className={styles.themeToggle} type="button" title={action} aria-label={action} onClick={onToggle}>
      <span className={styles.themeIcon} data-icon={theme === 'dark' ? 'sun' : 'moon'} aria-hidden="true" />
    </button>
  );
}
