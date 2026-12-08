import styles from './Cinema.module.css';

export function Brand() {
  return (
    <div className={styles.brand}>
      <span className={styles.brandIcon} aria-hidden="true"><i /></span>
      <span>Cinema<span className={styles.brandAccent}>Agent</span></span>
    </div>
  );
}
