import React from 'react';
import { ChevronDown, Tag } from 'lucide-react';
import type { CategoryDto } from '../../api/types';

interface CategoryFilterSelectProps {
  categories: CategoryDto[];
  value: string;
  onChange: (categoryId: string) => void;
  isT1: boolean;
  isLoading?: boolean;
  className?: string;
}

export const CategoryFilterSelect: React.FC<CategoryFilterSelectProps> = ({
  categories,
  value,
  onChange,
  isT1,
  isLoading = false,
  className = '',
}) => {
  return (
    <div className={`relative ${className}`}>
      <Tag className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
      <select
        value={value}
        onChange={(e) => onChange(e.target.value)}
        aria-label="Filtrar por categoría"
        disabled={isLoading && categories.length === 0}
        className={`h-12 w-full appearance-none rounded-xl border border-slate-200 bg-white pl-10 pr-10 text-sm font-semibold text-slate-700 shadow-sm transition focus:outline-none focus:ring-2 touch-manipulation ${
          isT1 ? 'focus:border-indigo-500 focus:ring-indigo-500/20' : 'focus:border-emerald-500 focus:ring-emerald-500/20'
        }`}
      >
        <option value="ALL">Todas las categorías</option>
        {categories.map((cat) => (
          <option key={cat.id} value={cat.id}>
            {cat.name}
          </option>
        ))}
      </select>
      <ChevronDown className="pointer-events-none absolute right-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
    </div>
  );
};
