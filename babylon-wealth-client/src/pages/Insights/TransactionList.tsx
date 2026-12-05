import { formatCurrency } from '../../utils/format';
import type { PlaidTransactionDto } from '../../types/plaid';
import { shortDate } from './dates';

function TransactionRow({ t }: { t: PlaidTransactionDto }) {
  const moneyIn = t.amount < 0;
  return (
    <li className="ti-txn">
      <div className="ti-txn__main">
        <div className="ti-txn__name">
          {t.name}
          {t.pending && <span className="ti-pill ti-pill--pending">Pending</span>}
        </div>
        <div className="ti-txn__meta">{shortDate(t.date)} · {t.category} · {t.accountName}</div>
      </div>
      <div className={`ti-txn__amount ${moneyIn ? 'ti-pos' : ''}`}>
        {moneyIn ? '+' : '−'}{formatCurrency(Math.abs(t.amount))}
      </div>
    </li>
  );
}

export function TransactionList({ items, empty }: { items: PlaidTransactionDto[]; empty: string }) {
  if (items.length === 0) return <p className="ti-empty">{empty}</p>;
  return <ul className="ti-txn-list">{items.map((t) => <TransactionRow key={t.transactionId} t={t} />)}</ul>;
}
