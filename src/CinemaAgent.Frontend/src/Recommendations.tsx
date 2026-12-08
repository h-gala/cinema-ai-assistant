import type { Recommendation } from './api';
import styles from './Cinema.module.css';

const dateLabel = new Intl.DateTimeFormat('pl-PL', {
  weekday: 'short', day: 'numeric', month: 'long', timeZone: 'UTC',
});

export function Recommendations({ cards }: { cards: Recommendation[] }) {
  return (
    <ul className={styles.cards}>
      {cards.map(card => (
        <li key={card.movieId} className={styles.card}>
          <div className={styles.cardTop}>
            <div className={styles.poster} aria-hidden="true" />
            <div className={styles.cardCopy}>
              <h3>{card.title}</h3>
              <p className={styles.metadata}>
                {[...card.genres, card.minutes ? `${card.minutes} min` : null, card.ageRating].filter(Boolean).join(' · ')}
              </p>
              {card.reason && <p className={styles.reason}>{card.reason}</p>}
            </div>
          </div>
          <ul className={styles.screenings} aria-label={`Seanse filmu ${card.title}`}>
            {card.screenings.map(screening => (
              <li key={screening.reference} className={styles.screening}>
                <time dateTime={`${screening.date}T${screening.time}`}>{screening.time}</time>
                <div className={styles.screeningPlace}>
                  <strong>{screening.cinema}</strong>
                  <small>{dateLabel.format(new Date(`${screening.date}T12:00:00Z`))}
                    {screening.format && ` · ${screening.format}`}</small>
                </div>
                {screening.ticketUrl && (
                  <a className={styles.ticket} href={screening.ticketUrl} target="_blank" rel="noreferrer"
                    aria-label={`Kup bilet na ${card.title}, ${screening.cinema}, ${screening.time} (nowa karta)`}>
                    Kup bilet <i className={styles.externalArrow} aria-hidden="true" />
                  </a>
                )}
              </li>
            ))}
          </ul>
        </li>
      ))}
    </ul>
  );
}
