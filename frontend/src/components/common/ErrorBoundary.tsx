import React from 'react';

interface ErrorBoundaryState {
  hasError: boolean;
  message: string;
}

export class ErrorBoundary extends React.Component<{ children: React.ReactNode }, ErrorBoundaryState> {
  state: ErrorBoundaryState = { hasError: false, message: '' };

  static getDerivedStateFromError(error: Error): ErrorBoundaryState {
    return { hasError: true, message: error?.message || 'Unexpected rendering error' };
  }

  render() {
    if (this.state.hasError) {
      return (
        <div className="flex min-h-screen items-center justify-center bg-[#faf8f5] p-6">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-6 text-center shadow-sm">
            <h1 className="font-serif text-xl font-semibold text-[#1c1917]">Unable to display this screen</h1>
            <p className="mt-2 text-xs text-[#57534e]">{this.state.message}</p>
            <button
              type="button"
              onClick={() => window.location.reload()}
              className="mt-4 rounded-lg bg-[#065f46] px-4 py-2 text-xs font-semibold text-white hover:bg-[#064e3b] cursor-pointer"
            >
              Reload Application
            </button>
          </div>
        </div>
      );
    }
    return this.props.children;
  }
}
