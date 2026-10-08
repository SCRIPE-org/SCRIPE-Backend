import os

def fix_corrupted_characters(dir_path):
    replacements = {
        "â€”": "—",
        "â€¢": "•"
    }
    
    count = 0
    for root, _, files in os.walk(dir_path):
        for file in files:
            if not file.endswith('.cs'):
                continue
                
            filepath = os.path.join(root, file)
            try:
                with open(filepath, 'r', encoding='utf-8') as f:
                    content = f.read()
            except UnicodeDecodeError:
                continue
                
            modified = False
            for k, v in replacements.items():
                if k in content:
                    content = content.replace(k, v)
                    modified = True
                    
            if modified:
                with open(filepath, 'w', encoding='utf-8') as f:
                    f.write(content)
                count += 1
                
    print(f"Fixed {count} files")

if __name__ == "__main__":
    fix_corrupted_characters(r"d:\01_PROJECTS\SCRIPE\SCRIPE-Backend\src")
