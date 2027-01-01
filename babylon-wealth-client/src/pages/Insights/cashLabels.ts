import type { PlaidAccountDto } from '../../types/plaid';

interface CashLabel {
  /** What the money in this account is for. Shown in bold. */
  purpose: string;
  /** The account's everyday name, shown under the purpose. */
  account: string;
  /** Part of the bank's name as Plaid reports it, lower case. */
  bank: string;
  subtype: 'checking' | 'savings';
}

/** Which account holds which slice of the money. Change the labels here. */
const CASH_LABELS: CashLabel[] = [
  { purpose: 'Necessities (50%)', account: 'Chase Checking', bank: 'chase', subtype: 'checking' },
  { purpose: 'Investing (15%)', account: 'SoFi Savings', bank: 'sofi', subtype: 'savings' },
  { purpose: 'Travel (15%)', account: 'BofA Checking', bank: 'bank of america', subtype: 'checking' },
  { purpose: 'Savings (10%)', account: 'BofA Savings', bank: 'bank of america', subtype: 'savings' },
  { purpose: 'Shopping (10%)', account: 'SoFi Checking', bank: 'sofi', subtype: 'checking' },
];

/** The label for a cash account, or undefined for one that isn't in the list (it then shows the bank's own name). */
export function cashLabel(a: PlaidAccountDto): CashLabel | undefined {
  const bank = a.institutionName.toLowerCase();
  return CASH_LABELS.find((l) => l.subtype === a.subtype && bank.includes(l.bank));
}
