import os
import re

def process_xml_docs(src_path):
    print("Fixing XML documentation on DbContext and EntityConfiguration classes...")
    
    updated_files = 0
    
    for root, _, files in os.walk(src_path):
        for file in files:
            if not file.endswith(".cs"):
                continue
                
            path = os.path.join(root, file)
            try:
                with open(path, 'r', encoding='utf-8-sig') as f:
                    content = f.read()
            except Exception as e:
                continue
                
            original_content = content
            
            # Find public classes that implement IEntityTypeConfiguration
            # e.g., public class BusinessUnitConfiguration : IEntityTypeConfiguration<BusinessUnit>
            # Or DbContext classes
            # We want to add /// <summary> above them if they don't have one
            
            # Find all public classes
            class_pattern = r'(?<!/// <summary>\n)(?<!/// </summary>\n)(\s*)(public\s+(?:sealed\s+)?class\s+(\w+)\s*:\s*(?:IEntityTypeConfiguration<\w+>|DbContext))'
            
            def replacer(match):
                indent = match.group(1)
                class_decl = match.group(2)
                class_name = match.group(3)
                
                # Check if there is already a summary (the negative lookbehind handles exact matches, but sometimes there are spaces or other tags)
                # To be safer, let's just use regex substitution.
                
                doc = f"{indent}/// <summary>\n{indent}/// Configuration for {class_name}.\n{indent}/// </summary>\n{indent}{class_decl}"
                return doc

            new_content = re.sub(class_pattern, replacer, content)
            
            # Same for anything ending with DbContext
            class_pattern_db = r'(?<!/// <summary>\n)(?<!/// </summary>\n)(\s*)(public\s+(?:sealed\s+)?class\s+(\w+DbContext)\s*:\s*DbContext)'
            
            def replacer_db(match):
                indent = match.group(1)
                class_decl = match.group(2)
                class_name = match.group(3)
                doc = f"{indent}/// <summary>\n{indent}/// Database context for {class_name}.\n{indent}/// </summary>\n{indent}{class_decl}"
                return doc
                
            new_content = re.sub(class_pattern_db, replacer_db, new_content)
            
            # Since my regex might be too strict with lookbehinds on whitespace, let's just do a simpler search
            # We will split the file by lines and process.
            lines = content.split('\n')
            new_lines = []
            
            i = 0
            changed = False
            while i < len(lines):
                line = lines[i]
                if 'public class' in line or 'public sealed class' in line:
                    if 'IEntityTypeConfiguration<' in line or 'DbContext' in line:
                        # Check if previous lines contain summary
                        has_doc = False
                        # Look up up to 5 lines above
                        for j in range(max(0, i-5), i):
                            if '///' in lines[j] or '<summary>' in lines[j]:
                                has_doc = True
                                break
                        
                        if not has_doc:
                            # Extract class name
                            m = re.search(r'class\s+(\w+)', line)
                            if m:
                                class_name = m.group(1)
                                indent = line[:len(line) - len(line.lstrip())]
                                new_lines.append(f"{indent}/// <summary>")
                                new_lines.append(f"{indent}/// Documentation for {class_name}.")
                                new_lines.append(f"{indent}/// </summary>")
                                changed = True
                new_lines.append(line)
                i += 1
                
            if changed:
                new_content = '\n'.join(new_lines)
                with open(path, 'w', encoding='utf-8-sig') as f:
                    f.write(new_content)
                updated_files += 1

    print(f"Updated {updated_files} files with XML docs.")

if __name__ == '__main__':
    src_path = r'D:\01_PROJECTS\SCRIPE\SCRIPE-Backend\src'
    process_xml_docs(src_path)
