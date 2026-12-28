// ForkPlus.GoRegex uses Go's regexp parser and matcher on all desktop targets.
// One request per process. Neither the pattern nor the commit message goes in argv.
package main

import (
	"encoding/json"
	"fmt"
	"os"
	"regexp"
)

func main() {
	var request struct {
		Pattern string
		Message *string // omitted for syntax checks
	}
	if err := json.NewDecoder(os.Stdin).Decode(&request); err != nil {
		os.Exit(3)
	}
	rule, err := regexp.Compile(request.Pattern)
	if err != nil {
		fmt.Print(err)
		os.Exit(2)
	}
	if request.Message != nil && !rule.MatchString(*request.Message) {
		os.Exit(1)
	}
}
