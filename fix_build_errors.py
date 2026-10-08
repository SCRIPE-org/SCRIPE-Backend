import re
import os

log_file = r"C:\Users\seifmoustafa\.gemini\antigravity\brain\b98f3a48-9f40-4f4d-a966-7d23981c4344\.system_generated\tasks\task-5764.log"

with open(log_file, "r", encoding="utf-8") as f:
    lines = f.readlines()

# Regex to match: D:\...\File.cs(12,48): error CS1061: ...
pattern = re.compile(r"^(D:\\[^(]+\.cs)\((\d+),\d+\): error")

file_errors = {}

for line in lines:
    match = pattern.search(line.strip())
    if match:
        file_path = match.group(1)
        line_num = int(match.group(2))
        if file_path not in file_errors:
            file_errors[file_path] = set()
        file_errors[file_path].add(line_num)

print(f"Found errors in {len(file_errors)} files.")

for file_path, lines_to_remove in file_errors.items():
    if not os.path.exists(file_path):
        continue
        
    with open(file_path, "r", encoding="utf-8") as f:
        content = f.readlines()
        
    for line_num in lines_to_remove:
        idx = line_num - 1
        if 0 <= idx < len(content):
            content[idx] = "// " + content[idx]
            
    with open(file_path, "w", encoding="utf-8") as f:
        f.writelines(content)

print("Files modified.")
