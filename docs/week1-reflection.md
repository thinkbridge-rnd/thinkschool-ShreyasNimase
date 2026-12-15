# Week 1 reflection

## What did AI speed up the most?

Debugging, testing and setup were the biggest help. JWT auth, OpenTelemetry, Application Insights and Azure deployment were known to me, but it was my first time implementing them, and AI made it possible in such a short time. It saved time on setup code, fixing errors, understanding how services work together, writing tests, refactoring and documentation.

## Where was AI subtly wrong, and how did I catch it?

A clear example was Application Insights. The generated Bicep set the environment variable `APPLICATIONINSIGHTS_CONNECTION_STRING`, but my app reads `ApplicationInsights:ConnectionString`. Nothing failed, there was no error, and the deployed app silently sent no telemetry. I caught it only because I checked the live app with a KQL query and the results were empty. The fix was to set `ApplicationInsights__ConnectionString` instead.

Similar things happened with JWT secret key configuration and with settings that worked locally but failed inside the container. AI also suggested a different folder structure, which I restructured after learning the standard one, and it sometimes ran git commands on its own, so I wrote a `CLAUDE.md` file with rules it must follow. I learned not to follow suggestions blindly, and to check logs, test endpoints and run things step by step.

## What is my weakest skill, and what is my plan for it?

Distributed tracing and observability. I understand basic logs and traces, but I want to be stronger with OpenTelemetry, correlation IDs and Azure Monitor. I also still get bugs during deployment and get confused by some Azure services. Before Week 2 starts I will review my code, improve its structure, revise the concepts I feel less confident about, and look through the Week 2 topics.

## What surprised me about the pace?

How much I could do in 5 days. It was more challenging than my practice projects because the tasks needed critical thinking, but I built and deployed a real backend project: an ASP.NET API with JWT authentication, EF Core, testing, logging, tracing, CI/CD and container deployment, running live on Azure. Seeing it live gave me a lot of confidence.

The pace also needed good time management. For some days I worked almost 12 hours on coding, debugging, deployment and documentation, and each task depended on the previous one. Working with the other interns helped too: discussing problems showed me that one problem can have several solutions, and that we should choose the most efficient one. The friends I made here will surely help me grow in my further journey, and the environment made learning more enjoyable and motivating.

Overall, Week 1 improved my debugging, communication and time management, and gave me the confidence that I can build and deploy a real project in a short time. I am excited for the next challenges, and I can see myself as a software engineer with a spirit of contributing to the company.
