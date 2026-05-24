# Plan v1: Technical Explanation Log

This document tracks questions and answers regarding the technical implementation of **Plan v1 (Handoff Ticket T1)**. Use this as a reference to understand the architecture, environment setup, and sidecar integration.

---

## 1. Initial Assessment (Line 5)

**Question:** 
> The pipeline is a C# (.NET 10) project with a clean stage-based architecture. `PipelineConfig` is a large immutable record parsed from CLI args. `SegmentClassificationStage` currently hard-wires `PlaceholderSegmentClassifier`. `ISegmentClassifier` is the correct plug-in point. `ml/requirements.txt` uses loose version pins and is missing the FastAPI/uvicorn/torch/ifcopenshell stack entirely. No sidecar management code exists anywhere in `PipelineRunner/Program.cs`. 
> 
> **What does this mean?**

**Answer:**
This is a technical audit of the project's state before the BIM-Net++ integration. Here is the breakdown:

1.  **Architecture:** The project uses C# (.NET 10) and is organized into "Stages" (like an assembly line).
2.  **Configuration:** Settings (`PipelineConfig`) are set at the start and cannot be changed (immutable), coming from the user's command-line inputs.
3.  **The "Fake" Component:** The classification stage is currently using a "Placeholder" (fake) script. It is "hard-wired," meaning it's difficult to swap without code changes.
4.  **The Fix:** `ISegmentClassifier` is the interface we should use to plug in the real AI model properly.
5.  **Missing Python Libraries:** The `ml/requirements.txt` file is missing the critical "brain" (Torch), the "server" (FastAPI/Uvicorn), and the "BIM reader" (IfcOpenShell) needed for the AI.
6.  **No Sidecar Logic:** There is no code yet to help the C# app automatically start or stop the Python AI process (the "Sidecar").

---

## 2. Infrastructure & Communication (Line 9)

**Question:**
> T1 is purely infrastructure: pin the Python environment, scaffold the FastAPI sidecar, and wire C# auto-launch + config. No ML model logic is touched yet — that is T3. The plan follows the ticket's five work items in dependency order: Python env → sidecar → C# config additions → auto-launch logic.
> 
> **Explain this, and: What is FastAPI? What is a sidecar? Why FastAPI? Why a web connection? What is a Python environment?**

**Answer:**
This line explains that we are building the "plumbing" before installing the "faucets." Here are the definitions:

*   **Infrastructure (T1):** This means we aren't writing the AI's "brain" yet. We are setting up the folders, the server, and the connection so the C# app can talk to Python.
*   **Python Environment:** Think of this as a **"private toolbox"** for your project. Instead of installing Python libraries globally on your whole computer (which can cause conflicts), we create a specific environment that only contains the exact versions of the tools (like Torch or NumPy) this project needs.
*   **FastAPI:** This is a **web server framework** for Python. It allows us to turn a Python script into a "service" that can receive requests (like "Hey, classify this point cloud!") and send back answers.
*   **Sidecar Pattern:** This is an architectural design. The C# Pipeline is the **"Main Car,"** and the Python AI is the **"Sidecar."** They are two separate programs that run at the same time and are physically attached by a communication link.
*   **Why a Web Connection (HTTP)?**
    *   **Different Languages:** C# and Python speak different languages. They can't easily share the same memory. 
    *   **The Translator:** A web connection (sending data over `localhost`) acts as a universal translator. C# sends a "Request" (Web message), and Python sends a "Response."
*   **Why FastAPI?**
    1.  **Speed:** It is one of the fastest Python frameworks available.
    2.  **Automatic Docs:** It creates a web page where you can test the AI manually.
    3.  **Simplicity:** It makes the connection between C# and Python very easy to write and maintain.

---

## 3. Python Dependencies & Pinning (Lines 13-32)

**Question:**
> Explain the `ml/requirements.txt` part. What does each name refer to? Why use them? What are the version numbers and why were they chosen?
> 
> | Package | Pinned version |
> |---|---|
> | `torch` | `2.1.2` |
> | `fastapi` | `0.110.0` |
> | `uvicorn` | `0.29.0` |
> | ... and so on | ... |

**Answer:**
This section is about creating the **"Recipe List"** for your Python environment. 

### Why "Pin" the versions?
"Pinning" means writing `package == version`. We do this so that the code never breaks because of a surprise update. If we didn't pin, and a new version of `torch` came out tomorrow that changed how it works, your project would stop working. These specific numbers are a **"Certified Compatible Stack"**—they are known to work together perfectly.

### Package Breakdown:

| Name | What is it? | Why use it for this project? |
| :--- | :--- | :--- |
| **`torch`** | PyTorch (The AI Engine) | This is the "brain." It runs the BIM-Net++ neural network that classifies your point cloud. |
| **`fastapi`** | Web Framework | The communication layer. It lets the C# app "call" the Python AI like a website. |
| **`uvicorn`** | The Server Engine | It is the actual engine that keeps the FastAPI server running in the background. |
| **`pydantic`** | Data Validator | It acts as a "security guard," making sure the data coming from C# is formatted correctly before the AI processes it. |
| **`numpy`** | Matrix Math | Point clouds are just giant lists of numbers. NumPy is the fastest way to do math on those millions of points. |
| **`scipy`** | Scientific Tools | Handles complex 3D geometry calculations (like rotating or scaling the cloud). |
| **`open3d`** | 3D Data Library | A specialized tool for reading and processing 3D files (like `.ply` or `.las`). |
| **`ifcopenshell`** | BIM Reader | Allows the code to understand and interact with IFC files (the industry standard for BIM models). |
| **`scikit-learn`** | ML Toolkit | Used for "classic" machine learning, like clustering points together into groups. |
| **`pandas`** | Data Tables | Like "Excel for code." It helps organize the results and labels for each segment. |

**Why these specific numbers?**
They are chosen for **Stability** and **Hardware Support**. For example, `torch 2.1.2` is specifically paired with `CUDA 12.1` to ensure the AI can use your computer's Graphics Card (GPU) for maximum speed.

---

## 4. Weights and the Sidecar Worker (Lines 36-60)

**Question:**
> Explain the `ml/weights/` directory, SHA256SUMS, and the `bimnet_worker.py` logic. What are "Lifespan context", "Voxel grids", and "Health routes"?

**Answer:**

### The Weights Folder (`ml/weights/`)
*   **What are Weights?** Weights are the "trained memory" of the AI. Without weights, the BIM-Net++ model is just empty code that doesn't know anything.
*   **`.gitignore`:** We hide this folder from GitHub because weights files are huge (GBs). We don't want to slow down your Git commands.
*   **`SHA256SUMS`:** This is a **Security Fingerprint**. It ensures that the model you downloaded is 100% correct and hasn't been corrupted. If the fingerprint changes, the code will refuse to run.

### The Sidecar Worker (`bimnet_worker.py`)
This is the actual Python program that "hosts" the AI.

*   **Lifespan Context:** This is an optimization. It makes the Python app load the AI into memory **one time** at the very beginning. If we loaded the AI every time the C# app asked a question, it would take several seconds for every single point—way too slow!
*   **`GET /health` Route:** This is a simple "Ping." The C# app calls this to see if the Python sidecar is finished starting up. It's like asking, "Are you ready to work yet?"
*   **`POST /predict_bimnet` Route:** The main task. 
    *   **Voxel Grid (96x96x96):** The point cloud is chopped into a 3D grid of small cubes (voxels), like a Minecraft world. The AI looks at this 96x96x96 block to decide what it is.
    *   **Confidence:** The AI doesn't just say "This is a Wall." It says "I am 95% sure this is a Wall." The confidence score helps the C# app decide if it should trust the result.

---

## 5. Model Integrity & Security Deep Dive (Lines 36-44)

**Question:** 
> Why do we follow this specific sequence for the weights directory? What does the weights file actually look like inside, and what information is in it? Is it the file from the BIM-Net site? What exactly is hashing and SHA-256?

**Answer:**
This section of the plan focuses on **Model Integrity and Repository Management**. When working with Machine Learning (ML) in a shared codebase, we use these steps to handle large files and ensure security.

### Why this sequence?
We follow this order to keep the project "clean" and ensure it works for every developer:
1.  **Create directory + `.gitkeep`**: Git doesn't track empty folders. The `.gitkeep` placeholder ensures the folder structure exists for anyone who clones the repository.
2.  **`.gitignore`**: ML weights are massive (often GBs). We "ignore" them to keep the Git repository small and fast, preventing it from becoming bloated.
3.  **`SHA256SUMS`**: Since the file isn't in Git, we need a way to verify that a manual download is correct and not corrupted.

### The Weights File (`.pth`)
*   **What it looks like:** It is a **binary file**. If you open it in a text editor, it looks like "gibberish" (random symbols).
*   **What is in it:** It contains the "learned" parameters (millions of numbers) that the neural network uses to make predictions.
*   **Source:** Yes, this is the file typically downloaded from the official BIM-Net++ site or repository.

### Hashing and SHA-256
Think of a **Hash** as a **Digital Fingerprint**.
*   **What is Hashing?** It is a mathematical function that turns any file into a unique, fixed-length string of characters. If you change even one bit in the file, the hash changes completely.
*   **What is SHA-256?** This is a specific, very secure hashing algorithm. We use it to:
    1.  **Verify Integrity:** Ensure the file wasn't corrupted during download.
    2.  **Ensure Versioning:** Guarantee that everyone is using the exact same version of the AI model.
---

## 6. The FastAPI Sidecar Worker (`bimnet_worker.py`) (Line 48)

**Question:** 
> Explain in detail what has been done in `ml/bimnet_worker.py` and why. What is the sidecar concept? Why use lifespan context? What are the health and prediction routes for?

**Answer:**
This section describes the creation of the **"Brain"** of your AI system. Since your main program is in C# but the AI is in Python, this file acts as a **bridge**.

### The "Sidecar" Concept
*   **What:** We created a Python script using **FastAPI**.
*   **Why:** In software architecture, a "Sidecar" is a secondary process that helps the main one. C# handles the heavy point cloud data, while Python handles the AI. They talk to each other over a local web connection (`localhost`), allowing each language to do what it does best.

### Lifespan Context (The "One-Time Load")
*   **What:** We use an `@asynccontextmanager` to load the model **only once** at startup.
*   **Why:** Loading a massive AI model (1GB+) takes 5–10 seconds. If we reloaded it for every classification, the system would be unusable. By loading it once and keeping it in RAM, it is ready for instant use.
*   **CUDA vs. CPU:** The code automatically uses your NVIDIA Graphics Card (GPU) if available for maximum speed; otherwise, it falls back to the CPU.

### The Health Route (`GET /health`)
*   **What:** A simple URL that returns "OK."
*   **Why:** When C# starts the Python sidecar, it needs to know: *"Are you ready yet?"* C# pings this route repeatedly. As soon as it gets an "OK," it knows the model is fully loaded and ready to work.

### The Prediction Route (`POST /predict_bimnet`)
This is the core "Work Order" for the AI.
*   **Validation (Quality Gate):** We use **Pydantic** to ensure the data is a perfect 96x96x96 grid. This catches errors early before they reach the AI brain.
*   **Voxel Grid (96x96x96):** Point clouds are squeezed into a standard 3D grid of cubes. This ensures the AI always sees a consistent "picture" regardless of the room's physical size.
*   **Torch Conversion:** We translate the grid into a "Tensor" (mathematical matrix) so the PyTorch engine can process it.
*   **Confidence Scores:** The AI returns a score (e.g., 0.95). This tells the C# code how sure the AI is about its classification (e.g., "95% sure this is a wall").

### Startup Invocation (Line 65)
**Question:** 
> What does this command mean: `conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 0.0.0.0 --port 8000`? What is Conda, and what does this specific function do?

**Answer:**
This command is the **"Ignition Switch"** that starts the Python sidecar.

*   **What is Conda?** Conda is a **Virtual Environment Manager**. Think of it as a "private bubble" for your project. It ensures that the Python libraries used for this project (like Torch 2.1.2) don't get mixed up with other Python versions on your computer.
*   **`conda run -n scan2bim`**: This tells your computer: *"Go into the 'scan2bim' bubble and run the following command."* This ensures the AI has all the right tools available to it.
*   **`uvicorn ml.bimnet_worker:app`**:
    *   **`uvicorn`**: The engine that powers the FastAPI web server.
    *   **`ml.bimnet_worker:app`**: Tells Uvicorn to look in the `ml` folder, find the `bimnet_worker.py` file, and start the `app` object inside it.
*   **`--host 0.0.0.0 --port 8000`**: This sets the "Address" of the server. Port `8000` is the specific "door" the C# program will knock on to talk to the AI.
    *   **Why 8000?**: It is the industry-standard "alternative" port for web development. It avoids conflicts with system ports (like 80 or 443) and doesn't require administrator privileges. It acts like a "phone extension" so C# knows exactly where to find the Python AI.

---

## 7. Configuration & Command-Line Parsing (Line 70)

**Question:** 
> Explain Section 4 in detail. Why did we do each step? What is "parsing" and "flags"? Why is parsing necessary? Why are we using a "stub" for Revit?

**Answer:**
This section is about giving your C# program the **"Instructions"** it needs to handle the new AI features.

### What is `PipelineConfig`?
Think of `PipelineConfig` as the **"Central Command Center"** for your project. Before the pipeline starts, it looks at this file to find out: "Where are the files?", "What is the quality level?", and now, "Where is the AI?"

### What is "Parsing" and "Flags"?
*   **A Flag (The Command):** When you run a program from the terminal, you type something like `--export-mode ifc`. The `--export-mode` part is the "Flag."
*   **Parsing (The Translation):** **Parsing** is the act of reading that text from the terminal and "translating" it into a variable inside the code. 
*   **Why?** So you can change how the program works **without changing the code**. If you want to use a different AI sensitivity, you just type a different flag in the terminal.

### Why did we do each specific step?

#### **4a & 4b. Properties and Enums**
*   **`ExportMode` Enum:** Instead of using "magic strings" (which are easy to mistype), an **Enum** forces the code to pick from a specific list (`Ifc`, `Revit`, `Both`). This prevents bugs.
*   **`BimNetEndpoint`:** The "phone number" for the Python AI. We put it here so it's easy to change if the AI moves to a different server.
*   **`TierAConfidenceThreshold` (0.75):** The **Sensitivity Dial**. It tells the AI how sure it must be (75%) before accepting a result.
*   **`SidecarAvailable`:** A **Status Light**. If the Python server fails to start, we flip this to `false` so the C# code knows not to try calling the AI.

#### **4c. Parsing in `FromArgs`**
This is where the actual "translation" happens. It takes the text from the command line and converts it into the data types the program needs (like turning the text "0.75" into a decimal number).

#### **4d. Grouping into `SidecarConfig`**
*   **Why:** For **Cleanliness**. By grouping sidecar-related settings together, the code stays organized.
*   **The Code:** `public SidecarConfig Sidecar { get; init; } = new();`
    *   **`{ get; init; }` (Safety):** This means the setting can only be set once at startup. It becomes "read-only" afterward, preventing bugs where settings are accidentally changed during execution.
    *   **`= new();` (Backup):** This ensures the object is never empty. If the user provides no settings, the program automatically uses the default "scan2bim" environment and port 8000.

### What is the "Command Line"? (CLI vs GUI)
*   **Is it the UI?** Yes, but it is a **CLI** (Command Line Interface) rather than a **GUI** (Graphical User Interface with buttons). 
*   **Who types on it?** The user (engineer/developer) types commands into a terminal (PowerShell/CMD). Instead of clicking a button, they type: `Pipeline.exe --export-mode revit`.
*   **Why?**
    1.  **Automation:** You can script the program to process 100 rooms overnight without any human clicking "Start" 100 times.
    2.  **Efficiency:** CLIs use far less memory and CPU power than fancy windows, leaving more power for the AI and point cloud processing.
    3.  **The "Hidden" UI:** Many professional programs with buttons (like Revit) actually work by sending "hidden" commands to a CLI like this one behind the scenes.

### What is a "Stub"?
Think of a **Stub** as a **"Dishwasher Hookup"** or a **"Coming Soon" Storefront**.
*   **The Analogy:** If you're building a house and know you'll want a dishwasher later, you install the **pipes** in the wall today even if the machine isn't there yet. It’s like a mall storefront with a "Coming Soon" sign—the door is there, but the shop isn't open.
*   **In Code:** The Revit Export doesn't exist yet, but by adding the `--export-mode revit` flag now, we are installing the "pipes."
*   **Why (Forward-Compatibility):** When you build the Revit feature in Phase 2, you just "plug it in." You don't have to rewrite the configuration or the command-line logic because the "hookup" is already waiting.

---

## 8. The Runtime Configuration Master (`pipeline_runtime.yaml`) (Line 110)

**Question:** 
> What is YAML? Why did we create this file, and what is its importance? Why do CLI flags take precedence over it?

**Answer:**
This section is about creating a **"Master Blueprint"** for your project’s settings.

### What is YAML?
**YAML** (rhymes with "camel") stands for "YAML Ain't Markup Language." It is a text format used to store settings. It uses **Indentation** (spaces) to group data, making it much easier for a human to read than other formats like code or JSON.

### Why did we create this file?
In this first stage (T1), `pipeline_runtime.yaml` acts as a **Reference Manual**.
*   **Centralized Knowledge:** Instead of searching through C# code for default values (like the 0.75 confidence threshold), anyone can open this simple text file to see the "Factory Settings."
*   **Standardization:** It ensures every developer on the team uses the same defaults (like Port 8000).

### The Importance of the File
1.  **Tuning:** It holds important numbers like `health_poll_interval_seconds`. If the AI takes longer to start on a slow computer, you can easily change the "timeout" here.
2.  **Future-Proofing:** While we currently use terminal commands, we are building the structure now so that eventually, the C# program will read this file directly.
3.  **Human-Readable:** It allows a non-programmer to see how the system is configured.

### Why do CLI Flags take precedence?
Imagine the YAML file is a **"Fixed Menu"** at a restaurant, but a CLI Flag is a **"Special Request."** 
*   If the YAML says the port is 8000, but you type `--port 9000` in the terminal, the program listens to **your specific instruction** for that run. This allows you to override the defaults whenever you need to without changing the master file.

---

## 9. The Automated Ignition System (Line 131)

**Question:** 
> Explain the sidecar auto-launch logic in detail. What is happening in the sequence diagram? What is the "behind the scenes" code doing? What is the purpose of this step and how does it connect to the whole pipeline?

**Answer:**
This section is about making your program **"Smart" and "Automated."** Without this logic, you would have to manually start the Python server every time you ran the C# app.

### The "Handshake" (Sequence Diagram)
The diagram describes a conversation between C# and the Python AI:
1.  **The Check:** C# first checks if the AI is already running (from a previous session).
2.  **The Launch:** If the AI is silent, C# "pushes the button" by running the Conda command to start the server.
3.  **The Waiting Room (Polling):** The AI takes time to load its "brain." C# pokes the AI every 2 seconds for up to 30 seconds.
4.  **The Decision (Fallback):** If the AI answers "OK," we start the work. If it stays silent for 30 seconds, C# doesn't crash; it simply says: *"The AI is unavailable, I will continue using only standard geometry rules."*

### Behind the Scenes (Implementation)
*   **`Process.Start`:** C#'s way of "double-clicking" the Python/Conda program to start it.
*   **`CreateNoWindow = true`:** This ensures the Python server runs silently in the background so you don't have messy terminal windows popping up.
*   **`HttpClient`:** The "digital telephone" C# uses to call the AI's `/health` extension to see if it is awake.

### The `PipelineContext` vs. `Config`
*   **Safety Logic:** We store the `SidecarAvailable` flag in the **Context** (the Live Data) rather than the **Config** (the static settings).
*   **Analogy:** If `Config` is your printed Map, `Context` is your GPS that updates live. We need to know *right now* if the AI is working, so it goes in the Context.

### Connection to the Whole Pipeline
This step is the **"Gatekeeper."** Later in the process, when the data reaches the **Classification Stage**, that stage looks at the `SidecarAvailable` flag we set here. 
*   **If True:** It sends the data to the high-tech AI. 
*   **If False:** It uses traditional "Tier-B" math rules instead. 
This makes your program **Robust**—it keeps working even if the AI environment is broken or missing.

---

## 10. Knowledge Management & Sustainability (Line 174)

**Question:** 
> Explain Sections 7 and 8 in detail. What is the purpose of updating the README and the living documentation? Why is this important for the whole pipeline?

**Answer:**
This final part of the plan is about **Knowledge Management**. In professional engineering, documenting the code is just as important as writing it.

### The `ml/README.md` (The "User Manual")
This is the instruction manual specifically for the Python AI component.
*   **Recreation:** It provides the exact commands to recreate the "private bubble" (Conda environment) so other developers can run your code.
*   **Debugging:** It explains how to start the sidecar manually. This is vital because if the AI fails to start automatically, running it manually allows a developer to see error messages (like GPU issues) that might be hidden otherwise.
*   **Security:** It documents the license restrictions and the SHA-256 verification steps for the model weights.

### Living Documentation (The "Project Brain")
"Living Documentation" refers to files that are updated continuously as the code changes, ensuring they never become outdated.

1.  **Architecture State:** This is the **Big Picture Map**. We update it so that anyone looking at the project can immediately see how the C# and Python components are connected via the sidecar pattern.
2.  **Pipeline Edits:** This is the **Development Diary**. We record that the "plumbing" (the sidecar wiring) is finished, even if the "real" AI logic is scheduled for a later stage (Ticket T3).

### Importance for the Pipeline
These steps ensure your project is **Sustainable**. 
*   **The README** helps you **Install** the project.
*   **The Architecture Doc** helps you **Understand** the project.
*   **The Pipeline Edits Doc** helps you **Track** your progress.
By maintaining these files, you ensure that you (and your team) won't forget how the system works after a few weeks, which is a common risk in long-term graduation projects.
