console.log("Hello, Shreyas");

// const n: number = "x";
// console.log(n);

/*
Output
Hello, Shreyas
x

..........................................
Surprise!
 Node.js executes the file even though n is declared as a number but assigned a string.

why ? - Node.js strips TypeScript type annotations but doesn't perform TypeScript type checking.
To catch this error, run:
npx tsc --noEmit hello.ts
You should see a type error.
*/
