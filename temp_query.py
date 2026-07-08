import sqlite3
import json

conn = sqlite3.connect(r'C:\Users\Aref\.local\share\mimocode\mimocode.db')
c = conn.cursor()

# Get text parts
c.execute('SELECT data FROM part WHERE session_id = ? AND json_extract(data, "$.type") = "text" ORDER BY time_created', ('ses_0bedec30effeWjZGZUFPdcdvZg',))
rows = c.fetchall()
print(f'Text parts: {len(rows)}')
for i, r in enumerate(rows):
    data = json.loads(r[0])
    text = data.get('text', '')
    print(f'\nText {i}: {text[:2000]}')

# Get tool parts
c.execute('SELECT data FROM part WHERE session_id = ? AND json_extract(data, "$.type") = "tool" ORDER BY time_created', ('ses_0bedec30effeWjZGZUFPdcdvZg',))
rows = c.fetchall()
print(f'\nTool parts: {len(rows)}')
for i, r in enumerate(rows):
    data = json.loads(r[0])
    tool_name = data.get('tool', 'unknown')
    state = data.get('state', {})
    print(f'\nTool {i}: {tool_name}')
    if 'input' in state:
        print(f'  Input: {str(state["input"])[:300]}')
    if 'output' in state:
        print(f'  Output: {str(state["output"])[:500]}')

conn.close()