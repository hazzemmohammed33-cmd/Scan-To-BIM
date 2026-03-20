import subprocess
import sys
import os

def run_command(command, cwd=None):
    print(f"Running: {' '.join(command)}")
    result = subprocess.run(command, cwd=cwd, capture_output=True, text=True)
    if result.returncode != 0:
        print(f"Error: {result.stderr}")
    return result

def main():
    repo_path = os.getcwd()
    
    # 1. Get user name for commit prefix
    user_name_result = run_command(["git", "config", "user.name"], cwd=repo_path)
    user_name = user_name_result.stdout.strip() if user_name_result.returncode == 0 else "Unknown"
    
    # 2. Stage changes
    run_command(["git", "add", "."], cwd=repo_path)
    
    # 3. Commit changes
    commit_msg = f"-{user_name}: chore: auto-sync by DevOps agent"
    run_command(["git", "commit", "-m", commit_msg], cwd=repo_path)
    
    # 4. Fetch
    run_command(["git", "fetch", "origin"], cwd=repo_path)
    
    # 5. Pull
    run_command(["git", "pull", "origin", "HEAD"], cwd=repo_path)
    
    # 6. Push
    push_result = run_command(["git", "push", "origin", "HEAD"], cwd=repo_path)
    
    if push_result.returncode == 0:
        print("Sync complete!")
    else:
        print("Sync failed or nothing to push.")

if __name__ == "__main__":
    main()
