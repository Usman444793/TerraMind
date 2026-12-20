/**
 * XSS-safe React Markdown renderer (renders pure React nodes, never uses innerHTML).
 */
function renderInline(text) {
  const parts = text.split(/(\*\*[^*]+\*\*|`[^`]+`)/g);
  return parts.map((part, idx) => {
    if (part.startsWith('**') && part.endsWith('**')) {
      return <strong key={idx} style={{ color: 'var(--text-strong)', fontWeight: 700 }}>{part.slice(2, -2)}</strong>;
    }
    if (part.startsWith('`') && part.endsWith('`')) {
      return <code key={idx}>{part.slice(1, -1)}</code>;
    }
    return <span key={idx}>{part}</span>;
  });
}

export function MarkdownBlock({ content }) {
  if (!content) return null;
  const lines = content.split('\n');
  const elements = [];
  let listItems = [];

  const flushList = (keyPrefix) => {
    if (listItems.length > 0) {
      elements.push(
        <ul key={`list-${keyPrefix}`}>
          {listItems.map((item, i) => (
            <li key={i}>{renderInline(item)}</li>
          ))}
        </ul>
      );
      listItems = [];
    }
  };

  lines.forEach((rawLine, idx) => {
    const line = rawLine.trim();
    if (!line) {
      flushList(idx);
      return;
    }
    if (line.startsWith('## ')) {
      flushList(idx);
      elements.push(<h2 key={idx}>{renderInline(line.slice(3))}</h2>);
    } else if (line.startsWith('### ')) {
      flushList(idx);
      elements.push(<h3 key={idx}>{renderInline(line.slice(4))}</h3>);
    } else if (line.startsWith('- ') || line.startsWith('* ') || /^\d+\.\s/.test(line)) {
      const cleaned = line.replace(/^([-*]|\d+\.)\s+/, '');
      listItems.push(cleaned);
    } else if (line.startsWith('> ')) {
      flushList(idx);
      elements.push(
        <blockquote
          key={idx}
          style={{
            borderLeft: '3px solid var(--crimson)',
            paddingLeft: 12,
            color: 'var(--chrome)',
            margin: '10px 0',
            fontStyle: 'italic'
          }}
        >
          {renderInline(line.slice(2))}
        </blockquote>
      );
    } else {
      flushList(idx);
      elements.push(
        <p key={idx} style={{ marginBottom: 8 }}>
          {renderInline(line)}
        </p>
      );
    }
  });

  flushList('end');
  return <div className="advisory-md">{elements}</div>;
}
